using Renderite.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Renderite.Unity
{
    public class RenderTextureAsset : Asset, IReadbackTexture
    {
        public RenderTexture Texture { get; private set; }

        RenderTexture _readbackBlit;

        public void Handle(SetRenderTextureFormat format)
        {
            AssetIntegrator.EnqueueProcessing(ApplyUpdate, format, false);
        }

        public void Handle(UnloadRenderTexture unload)
        {
            AssetIntegrator.EnqueueProcessing(Destroy, false);

            // Remove it from the manager
            RenderingManager.Instance.RenderTextures.RemoveAsset(this);

            PackerMemoryPool.Instance.Return(unload);
        }

        public void Handle(TextureReadbackTask task)
        {
            if (task.textureType != TextureReadbackTask.TextureReadbackType.RenderTexture)
                throw new InvalidOperationException($"Texture readback task is not for a render texture");

            ReadbackHelper.HandleReadback(task, AssetId, Texture, ref _readbackBlit);
        }

        void ApplyUpdate(object untypedFormat)
        {
            var format = (SetRenderTextureFormat)untypedFormat;

            // Destroy any previous render texture
            Destroy();

            var width = Mathf.Clamp(format.size.x, 4, 8192);
            var height = Mathf.Clamp(format.size.y, 4, 8192);
            var depth = Mathf.Max(format.depth, 0);

            Texture = new RenderTexture(width, height, depth, RenderTextureFormat.ARGBHalf);
            Texture.Create();

            if (format.filterMode == TextureFilterMode.Anisotropic)
            {
                Texture.filterMode = FilterMode.Trilinear;
                Texture.anisoLevel = format.anisoLevel;
            }
            else
            {
                Texture.filterMode = format.filterMode.ToUnity();
                Texture.anisoLevel = 0;
            }

            Texture.wrapModeU = format.wrapU.ToUnity();
            Texture.wrapModeV = format.wrapV.ToUnity();

            // Send message that update was completed
            var result = new RenderTextureResult();
            result.assetId = AssetId;
            result.instanceChanged = true;

            RenderingManager.Instance.SendAssetUpdate(result);

            PackerMemoryPool.Instance.Return(format);
        }

        void Destroy()
        {
            if(_readbackBlit != null)
                AssetIntegrator.EnqueueDelayedRemoval(FreeReadback);            

            if (Texture == null)
                return;

            UnityEngine.Object.Destroy(Texture);
        }

        void FreeReadback()
        {
            ReadbackHelper.FreeReadback(ref _readbackBlit);
        }
    }
}
