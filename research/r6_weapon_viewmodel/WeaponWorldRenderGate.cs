// Research-only prototype. Integrate into the prime's runtime assembly before use.
// Native Magicka gameplay state, Item.Update and animation are never changed.
using System;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;

namespace FirstPersonMod.Research.WeaponViewmodel
{
    /// <summary>
    /// Filters the original world-model enqueue for the LOCAL avatar's equipped
    /// items. This is separate from the native item's logic and spell updates.
    /// ObserveFrame must run from the game's update/input path every frame.
    /// A tracked dead avatar is retained until FPS is disabled or the scene changes.
    /// </summary>
    public static class WeaponWorldRenderGate
    {
        private static volatile object sScene;
        private static volatile Avatar sAvatar;
        private static volatile bool sEngaged;
        // Never hide a native item until a real, original-mesh foreground
        // replacement is available. The native renderer owns this switch.
        private static volatile bool sNativeViewmodelVerified;

        public static bool NativeViewmodelVerified
        {
            get { return sNativeViewmodelVerified; }
        }

        public static void SetNativeViewmodelVerified(bool verified)
        {
            sNativeViewmodelVerified = verified;
        }

        public static void ObserveFrame(object sceneIdentity, Avatar localAvatar,
            bool firstPersonEnabled)
        {
            if (!firstPersonEnabled || sceneIdentity == null)
            {
                Reset();
                return;
            }

            if (!Object.ReferenceEquals(sScene, sceneIdentity))
            {
                sEngaged = false;
                sAvatar = null;
                sNativeViewmodelVerified = false;
                sScene = sceneIdentity;
            }
            // Local-player resolution in RuntimeHooks.TryGetPlayer deliberately
            // fails on death. Keep the former identity so the last attached item
            // cannot remain hanging at its last animated transform.
            if (localAvatar != null && !localAvatar.Dead)
                sAvatar = localAvatar;
            sEngaged = true;
        }

        public static void Reset()
        {
            sEngaged = false;
            sAvatar = null;
            sNativeViewmodelVerified = false;
            sScene = null;
        }

        // IL adapter for BOTH Pickable.Update world-model and highlight queues.
        // FALSE for unrelated items, detached/dropped items, and thrown items
        // with a temporarily detached native animation.
        public static bool SuppressWorldMesh(object candidate)
        {
            if (!sEngaged || !sNativeViewmodelVerified) return false;
            Avatar avatar = sAvatar;
            Item item = candidate as Item;
            if (avatar == null || item == null || !item.Attached ||
                item.AnimationDetached || !Object.ReferenceEquals(item.Owner, avatar))
                return false;
            Attachment[] equipment = avatar.Equipment;
            if (equipment == null) return false;
            for (int i = 0; i < equipment.Length; i++)
                if (equipment[i] != null &&
                    Object.ReferenceEquals(equipment[i].Item, item))
                    return true;
            return false;
        }

        public static bool MayRenderViewmodel(Avatar avatar)
        {
            return sEngaged && avatar != null && !avatar.Dead &&
                   Object.ReferenceEquals(sAvatar, avatar);
        }
    }
}
