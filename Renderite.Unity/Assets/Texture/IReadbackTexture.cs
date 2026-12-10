using Renderite.Shared;
using System;
using System.Collections.Generic;
using System.Text;

namespace Renderite.Unity
{
    interface IReadbackTexture
    {
        void Handle(TextureReadbackTask task);
    }
}
