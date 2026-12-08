using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>
    /// `tv`: lists the videos of Mortar's Television mod and plays one for everyone. That mod plays all its videos in a
    /// loop on the host's clock, so to play one, the host moves the clock to where that video starts. The mod is
    /// optional and has no API, so it is reached by reflection.
    /// </summary>
    internal static class Tv
    {
        private const string MessageName = "linuxterminal.tv";
        private static readonly string[] Headers = { "#", "Length", "Video" };
        private const string PlayingColor = "#7CD992";
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // Television's own.
        private static FieldInfo files;
        private static FieldInfo lengths;
        private static FieldInfo clockOffset;
        private static FieldInfo channel;
        private static FieldInfo hostSchedule;
        private static MethodInfo makeSchedule;
        private static MethodInfo play;
        private static MethodInfo sendToAll;

        private static string missing; // Why not, when not available.

        // On other players' games: the host has this command too, so it can be asked to play something.
        private static bool hostCanPlay;

        private sealed class Video
        {
            internal readonly string Key; // What Television calls it: a file name, or "game:" and a clip name.
            internal readonly string Name;
            internal readonly double Length;
            internal double Start; // In the loop, in seconds.
            internal int Number; // In the list.

            internal Video(string key, double length)
            {
                Key = key;
                Length = length;

                // Commands are split at spaces, so more than one in a row could not be typed.
                string name = key.StartsWith("game:", StringComparison.Ordinal) ? key.Substring(5) : Path.GetFileNameWithoutExtension(key);
                Name = string.Join(" ", name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
        }

        /// <summary>Television is installed and the command is turned on.</summary>
        internal static bool Available { get; private set; }

        private static CustomMessagingManager Messages
        {
            get { return NetworkManager.Singleton == null ? null : NetworkManager.Singleton.CustomMessagingManager; }
        }

        private static bool IsHost
        {
            get { return NetworkManager.Singleton.IsServer; }
        }

        // With this off, every player's TV goes through the videos on its own.
        private static bool ChannelOn
        {
            get { return !(Property(channel.GetValue(null), "Value") is false); }
        }

        // ---------------------------------------------------------------- setup

        /// <summary>Call when the ship loads.</summary>
        internal static void Connect()
        {
            Available = false;
            hostCanPlay = false;
            try
            {
                Available = Plugin.TvCommand.Value && FindTelevision();
                if (Available && Messages != null)
                {
                    Messages.RegisterNamedMessageHandler(MessageName, Received);
                    FindOutIfHostCanPlay();
                }
            }
            catch (Exception e)
            {
                Available = false;
                missing = "tv: something went wrong, see the log";
                Plugin.Log.LogError(e);
            }
        }

        private static bool FindTelevision()
        {
            missing = "tv: needs the Television mod by Mortar";
            foreach (PluginInfo info in Chainloader.PluginInfos.Values)
            {
                // Not "== null". The game destroys the object plugins are on, so Unity says they are all null.
                Type type = ReferenceEquals(info.Instance, null) ? null : info.Instance.GetType();
                if (type == null || type.FullName != "Television.Plugin")
                {
                    continue;
                }

                files = type.GetField("videos", AnyStatic);
                lengths = type.GetField("lengths", AnyStatic);
                clockOffset = type.GetField("offset", AnyStatic);
                channel = type.GetField("channel", AnyStatic);
                hostSchedule = type.GetField("hostSchedule", AnyStatic);
                makeSchedule = type.GetMethod("Schedule", AnyStatic);
                play = type.GetMethod("Play", AnyStatic);
                sendToAll = type.GetMethod("SendStateToAll", AnyStatic);
                if (files != null && lengths != null && clockOffset != null && channel != null && hostSchedule != null
                    && makeSchedule != null && play != null && sendToAll != null)
                {
                    return true;
                }
                missing = "tv: this version of the Television mod is not supported";
            }
            return false;
        }

        // ---------------------------------------------------------------- messages

        // Other players send the host an empty message to ask if it is listening, or a video's key to play it. The host
        // only ever sends an empty one back, to say yes.

        private static void FindOutIfHostCanPlay()
        {
            try
            {
                if (!IsHost && !hostCanPlay)
                {
                    Send(NetworkManager.ServerClientId, "");
                }
            }
            catch (Exception e)
            {
                // Such as when still connecting. Every tv command tries again.
                Plugin.Log.LogWarning(e);
            }
        }

        private static void Send(ulong to, string key)
        {
            using (FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp, 4096))
            {
                writer.WriteValueSafe(key);
                Messages.SendNamedMessage(MessageName, to, writer);
            }
        }

        private static void Received(ulong sender, FastBufferReader reader)
        {
            try
            {
                string key;
                reader.ReadValueSafe(out key);
                if (!IsHost)
                {
                    hostCanPlay = true;
                }
                else if (key.Length == 0)
                {
                    Send(sender, "");
                }
                else
                {
                    PlayForEveryone(key);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }

        // ---------------------------------------------------------------- the command

        internal static string Run(string[] words, int columns)
        {
            if (!Available)
            {
                return missing;
            }
            try
            {
                return Answer(words, columns);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
                return "tv: something went wrong, see the log";
            }
        }

        private static string Answer(string[] words, int columns)
        {
            FindOutIfHostCanPlay();

            if (((string[])files.GetValue(null)).Length == 0)
            {
                return "tv: no videos found. Television comes without any, so install a video pack";
            }
            TVScript tv = FindTv();
            List<Video> videos = Read(tv);
            if (videos == null)
            {
                return "tv: still loading the videos, try again in a moment";
            }
            if (videos.Count == 0)
            {
                return "tv: none of the videos can be played on this computer";
            }

            Video playing = null;
            if (tv != null && tv.tvOn && ChannelOn)
            {
                double now = Clock(videos);
                playing = videos.FindLast(video => video.Start <= now);
            }

            // The loop is shuffled again every day. By name, the numbers stay the same.
            videos.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < videos.Count; i++)
            {
                videos[i].Number = i + 1;
            }

            int skip = words.Length > 1 && words[1] == "play" ? 2 : 1;
            string wanted = string.Join(" ", words, skip, words.Length - skip);
            if (wanted.Length == 0 || wanted == "list")
            {
                return Draw(videos, playing, columns) + (tv == null ? "There is no TV on the ship."
                    : "The TV is " + (tv.tvOn ? "on" : "off") + ". Type 'tv' and a number or name to play it for everyone.");
            }

            List<Video> matches = Match(videos, wanted);
            if (matches.Count == 0)
            {
                return "tv: no video called '" + wanted + "'";
            }
            if (matches.Count > 1)
            {
                return Draw(matches, playing, columns) + "tv: which one?";
            }
            return tv == null ? "tv: there is no TV on the ship" : Play(matches[0]);
        }

        private static string Play(Video video)
        {
            if (!ChannelOn)
            {
                return "tv: the host has to turn on Channel in Television's settings";
            }
            if (IsHost)
            {
                PlayForEveryone(video.Key);
            }
            else if (hostCanPlay)
            {
                Send(NetworkManager.ServerClientId, video.Key);
            }
            else
            {
                return "tv: the host needs Linux Terminal 1.7.0 or newer too";
            }
            return "Playing " + video.Name + ".";
        }

        /// <summary>Host only.</summary>
        private static void PlayForEveryone(string key)
        {
            TVScript tv = FindTv();
            List<Video> videos = tv == null || !ChannelOn ? null : Read(tv);
            Video video = videos == null ? null : videos.Find(candidate => candidate.Key == key);
            if (video == null)
            {
                return;
            }

            // Only ever forward. Television adds the same bit extra when it skips, to land inside the video.
            double loop = LoopLength(videos);
            double ahead = (video.Start - Clock(videos) + loop) % loop + 0.05;
            clockOffset.SetValue(null, (double)clockOffset.GetValue(null) + ahead);
            sendToAll.Invoke(null, new object[] { false });

            if (!tv.tvOn)
            {
                TurnOn(tv);
            }
            else if (tv.wasTvOnLastFrame)
            {
                play.Invoke(null, new object[] { tv });
            }
        }

        /// <summary>Presses the TV's button, so it turns on for everyone.</summary>
        private static void TurnOn(TVScript tv)
        {
            foreach (InteractTrigger trigger in UnityEngine.Object.FindObjectsOfType<InteractTrigger>())
            {
                int count = trigger.onInteract == null ? 0 : trigger.onInteract.GetPersistentEventCount();
                for (int i = 0; i < count; i++)
                {
                    if (trigger.onInteract.GetPersistentTarget(i) == tv)
                    {
                        trigger.onInteract.Invoke(GameNetworkManager.Instance.localPlayerController);
                        return;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- reading Television

        private static TVScript FindTv()
        {
            return UnityEngine.Object.FindObjectOfType<TVScript>();
        }

        /// <summary>
        /// In the order they play, or any order without a TV. Null if Television is still working out how long they are.
        /// </summary>
        private static List<Video> Read(TVScript tv)
        {
            if (lengths.GetValue(null) == null)
            {
                return null;
            }

            // Everyone follows the host's list, so someone else's own list does not matter.
            List<Video> videos = new List<Video>();
            List<(string, double)> fromHost = hostSchedule.GetValue(null) as List<(string, double)>;
            if (fromHost != null)
            {
                foreach ((string key, double length) in fromHost)
                {
                    videos.Add(new Video(key, length));
                }
            }
            else if (tv == null)
            {
                string[] paths = (string[])files.GetValue(null);
                double[] seconds = (double[])lengths.GetValue(null);
                for (int i = 0; i < paths.Length; i++)
                {
                    if (seconds[i] > 0) // Otherwise it cannot be played.
                    {
                        videos.Add(new Video(Path.GetFileName(paths[i]), seconds[i]));
                    }
                }
            }
            else
            {
                foreach (object show in (IEnumerable)makeSchedule.Invoke(null, new object[] { tv }))
                {
                    videos.Add(new Video((string)Property(show, "Key"), (double)Property(show, "Length")));
                }
            }

            double start = 0;
            foreach (Video video in videos)
            {
                video.Start = start;
                start += video.Length;
            }
            return videos;
        }

        /// <summary>How far into the loop everyone is, in seconds. The list must be in the order they play.</summary>
        private static double Clock(List<Video> videos)
        {
            return (NetworkManager.Singleton.ServerTime.Time + (double)clockOffset.GetValue(null)) % LoopLength(videos);
        }

        private static double LoopLength(List<Video> videos)
        {
            Video last = videos[videos.Count - 1];
            return last.Start + last.Length;
        }

        private static object Property(object target, string name)
        {
            PropertyInfo info = target == null ? null : target.GetType().GetProperty(name);
            return info == null ? null : info.GetValue(target, null);
        }

        // ---------------------------------------------------------------- finding and showing videos

        internal static void AddNames(List<string> pool)
        {
            pool.Add("list");
            try
            {
                List<Video> videos = Read(FindTv());
                if (videos != null)
                {
                    videos.ForEach(video => pool.Add(video.Name));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }

        /// <summary>By number, then by full name, then by part of the name.</summary>
        private static List<Video> Match(List<Video> videos, string wanted)
        {
            int number;
            if (int.TryParse(wanted, out number) && number >= 1 && number <= videos.Count)
            {
                return new List<Video> { videos[number - 1] };
            }

            Video exact = videos.Find(video => string.Equals(video.Name, wanted, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                return new List<Video> { exact };
            }
            return videos.FindAll(video => video.Name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string Draw(List<Video> videos, Video playing, int columns)
        {
            int numberWidth = Headers[0].Length;
            int lengthWidth = Headers[1].Length;
            foreach (Video video in videos)
            {
                numberWidth = Math.Max(numberWidth, Number(video, playing).Length);
                lengthWidth = Math.Max(lengthWidth, Duration(video.Length).Length);
            }

            // Names go last, because letters the game's font lacks can be any width. The 10 is for the borders.
            int nameWidth = Math.Max(8, columns - numberWidth - lengthWidth - 10);
            List<Table.Row> rows = new List<Table.Row>();
            foreach (Video video in videos)
            {
                string color = video == playing ? PlayingColor : null;
                rows.Add(new Table.Row
                {
                    Cells = new[]
                    {
                        Number(video, playing).PadLeft(numberWidth),
                        Duration(video.Length).PadLeft(lengthWidth),
                        Table.Clip(video.Name, nameWidth),
                    },
                    Colors = new[] { color, color, color },
                });
            }

            StringBuilder text = new StringBuilder();
            Table.Draw(text, Headers, rows, columns);
            return text.ToString();
        }

        private static string Number(Video video, Video playing)
        {
            return (video == playing ? "*" : "") + video.Number;
        }

        private static string Duration(double seconds)
        {
            int total = (int)Math.Round(seconds);
            string minutes = (total / 60 % 60).ToString();
            string rest = ":" + (total % 60).ToString("00");
            return total < 3600 ? minutes + rest : total / 3600 + ":" + minutes.PadLeft(2, '0') + rest;
        }
    }
}
