using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinuxTerminal
{
    /// <summary>
    /// Sharpens `view monitor`. The body cam is drawn into the radar picture, so both have to be raised.
    ///
    /// Textures are resized in place instead of replaced, so the ship's monitor and other mods, which point at the
    /// same textures, keep working.
    /// </summary>
    internal sealed class MonitorResolution : MonoBehaviour
    {
        private const int MaxSize = 4096;

        private sealed class Change
        {
            internal RenderTexture Texture;
            internal Camera Camera;
            internal int Width;
            internal int Height;
            internal FilterMode Filter;
        }

        private readonly List<Change> changes = new List<Change>();

        private IEnumerator Start()
        {
            // Let the game and other mods finish setting up their cameras.
            yield return null;
            yield return null;

            if (StartOfRound.Instance == null)
            {
                yield break;
            }
            Raise(StartOfRound.Instance.mapScreen);

            // TwoRadarMaps gives the terminal a radar of its own.
            Raise(GetComponent<ManualCameraRenderer>());
        }

        private void OnDestroy()
        {
            // The textures outlive the lobby. Put them back, or the next lobby would double them again.
            foreach (Change change in changes)
            {
                if (change.Texture != null)
                {
                    Resize(change.Camera, change.Texture, change.Width, change.Height);
                    change.Texture.filterMode = change.Filter;
                }
            }
            changes.Clear();
        }

        private void Raise(ManualCameraRenderer radar)
        {
            if (radar == null)
            {
                return;
            }

            Camera map = radar.mapCamera != null ? radar.mapCamera : radar.cam;
            Dictionary<Canvas, float> overlays = FindOverlays(map);

            float grown = Enlarge("Radar", map, Plugin.MapResolution.Value);
            foreach (KeyValuePair<Canvas, float> overlay in overlays)
            {
                StartCoroutine(KeepOverlaySize(overlay.Key, overlay.Value * grown));
            }

            Enlarge("Body cam", radar.headMountedCam, Plugin.BodycamResolution.Value);
        }

        /// <summary>Returns how many times larger the texture got.</summary>
        private float Enlarge(string label, Camera camera, int factor)
        {
            RenderTexture texture = camera == null ? null : camera.targetTexture;
            if (texture == null || factor <= 1 || changes.Exists(change => change.Texture == texture))
            {
                return 1f;
            }

            int width = texture.width;
            int height = texture.height;
            float scale = Mathf.Min(factor, (float)MaxSize / Mathf.Max(width, height));
            if (scale <= 1f)
            {
                return 1f;
            }

            changes.Add(new Change
            {
                Texture = texture,
                Camera = camera,
                Width = width,
                Height = height,
                Filter = texture.filterMode,
            });
            Resize(camera, texture, Mathf.RoundToInt(width * scale), Mathf.RoundToInt(height * scale));
            texture.filterMode = FilterMode.Bilinear;

            Plugin.Log.LogInfo(label + " resolution: " + width + "x" + height + " -> " + texture.width + "x" + texture.height);
            return scale;
        }

        private static void Resize(Camera camera, RenderTexture texture, int width, int height)
        {
            // Unity complains about resizing a texture while a camera is using it.
            bool attached = camera != null && camera.targetTexture == texture;
            if (attached)
            {
                camera.targetTexture = null;
            }

            texture.Release();
            texture.width = width;
            texture.height = height;
            texture.Create();

            if (attached)
            {
                camera.targetTexture = texture;
            }
        }

        // ---------------------------------------------------------------- names, compass and body cam frame

        /// <summary>Interface drawn on top of the radar, with its current scale.</summary>
        private static Dictionary<Canvas, float> FindOverlays(Camera map)
        {
            Dictionary<Canvas, float> overlays = new Dictionary<Canvas, float>();
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (map != null && canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceCamera
                    && canvas.worldCamera == map)
                {
                    overlays[canvas] = canvas.scaleFactor;
                }
            }
            return overlays;
        }

        /// <summary>
        /// Depending on how the overlay is set up, it either grows with the picture or stays the same number of
        /// pixels and so ends up too small. Let it settle, then correct it if needed.
        /// </summary>
        private static IEnumerator KeepOverlaySize(Canvas canvas, float wanted)
        {
            yield return null;
            yield return null;
            if (canvas == null || canvas.scaleFactor <= 0f)
            {
                yield break;
            }

            float correction = wanted / canvas.scaleFactor;
            if (Mathf.Abs(correction - 1f) < 0.01f)
            {
                yield break;
            }

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null || !scaler.enabled)
            {
                canvas.scaleFactor = wanted;
            }
            else if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
            {
                scaler.scaleFactor *= correction;
            }
            else if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                scaler.referenceResolution /= correction;
            }
        }
    }
}
