using Renderite.Shared;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Renderite.Unity
{
    public static class ReadbackHelper
    {
        public static void HandleReadback(TextureReadbackTask task, int assetId, UnityEngine.Texture texture,
            ref UnityEngine.RenderTexture _readbackBlit)
        {
            // Capture the task data. Since this is async processing, the task will be disposed before this completes
            // so we need to capture it here
            var result = new TextureReadbackResult();
            result.assetId = assetId;
            result.readbackTaskId = task.readbackTaskId;

            // If the texture is already gone, send failure
            if (texture == null)
            {
                result.success = false;

                // Inform the engine that this has completed and they can process the read back data
                RenderingManager.Instance.SendAssetUpdate(result);
                return;
            }

            // Do the readback directly into the buffer to avoid unecessary copies
            var buffer = RenderingManager.Instance.SharedMemory.AccessAsNativeArray(task.resultData);

            var source = texture;

            var readbackSupported = SystemInfo.IsFormatSupported(texture.graphicsFormat, UnityEngine.Experimental.Rendering.FormatUsage.ReadPixels);

            // When the readback format is not HDR (linear space), we assume it's expected in sRGB
            // If the texture is not in sRGB space (e.g. with RenderTextures, which will currently
            // always be HDR.
            // If the readback format is not HDR, we want to perform sRGB conversion on the GPU
            if (!readbackSupported || (!task.readbackFormat.IsHDR() && !texture.graphicsFormat.IsSRGB()))
            {
                var requestedFormat = task.readbackFormat.IsHDR() ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;

                switch (task.readbackFormat)
                {
                    case Shared.TextureFormat.RGB565:
                        requestedFormat = RenderTextureFormat.RGB565;
                        break;
                }

                if (_readbackBlit == null ||
                    _readbackBlit.format != requestedFormat ||
                    _readbackBlit.width != texture.width ||
                    _readbackBlit.height != texture.height)
                {
                    FreeReadback(ref _readbackBlit);

                    _readbackBlit = RenderTexture.GetTemporary(new RenderTextureDescriptor()
                    {
                        width = texture.width,
                        height = texture.height,
                        depthBufferBits = 0,
                        autoGenerateMips = false,
                        dimension = TextureDimension.Tex2D,
                        bindMS = false,
                        vrUsage = VRTextureUsage.None,
                        stencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None,
                        volumeDepth = 1,
                        shadowSamplingMode = ShadowSamplingMode.None,
                        msaaSamples = 1,

                        colorFormat = requestedFormat,
                        sRGB = true,
                    });
                }

                Graphics.Blit(texture, _readbackBlit);

                source = _readbackBlit;
            }

            AsyncGPUReadback.RequestIntoNativeArray(ref buffer, source, 0, task.readbackFormat.ToUnity(), readbackResult =>
            {
                // Indicate if this succeeded or not
                result.success = !readbackResult.hasError;

                // Inform the engine that this has completed and they can process the read back data
                RenderingManager.Instance.SendAssetUpdate(result);
            });
        }

        public static void FreeReadback(ref UnityEngine.RenderTexture _readbackBlit)
        {
            if (_readbackBlit != null)
            {
                RenderTexture.ReleaseTemporary(_readbackBlit);
                _readbackBlit = null;
            }
        }
    }
}
