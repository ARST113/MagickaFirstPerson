using System;

namespace MagickaFirstPerson
{
    // Access only on the render thread, immediately before RenderScene.
    internal sealed class RenderResourceSlot<T> where T : class, IDisposable
    {
        internal delegate T Factory();
        private object owner;
        private object device;
        private T resource;
        private bool attempted;

        internal T Get(object scene, object graphics, bool enabled, Factory create)
        {
            if (!enabled || scene == null || graphics == null)
            {
                Clear();
                return null;
            }
            if (!Object.ReferenceEquals(owner, scene) || !Object.ReferenceEquals(device, graphics))
            {
                Clear();
                owner = scene;
                device = graphics;
            }
            if (!attempted)
            {
                attempted = true;
                resource = create();
            }
            return resource;
        }

        internal void Clear()
        {
            T old = resource;
            resource = null;
            owner = null;
            device = null;
            attempted = false;
            if (old != null) old.Dispose();
        }
    }
}
