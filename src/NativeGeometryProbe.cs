// READ-ONLY, research-only runtime probe. All calls must occur on the XNA render
// thread, immediately after Magicka.Game.Draw -> RenderManager.RenderScene.
// It never creates a new model, patches the game or draws any triangles.
// It logs the game's OWN player skeleton, equipped staff and buffer readback.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead.Effects;
using XNAnimation;
using XNAnimation.Effects;

namespace FirstPersonMod.Research.Hands
{
    public static class NativeGeometryProbe
    {
        private static Avatar sLastAvatar;
        private static XNAnimation.SkinnedModel sLastSkinnedModel;
        private static Model sLastStaffModel;
        private static GraphicsDevice sLastDevice;
        private static string sLastResolveFailure;
        private static bool sResolveFailureLogged;
        private static FieldInfo sAvatarField;
        private static PropertyInfo sHudEnabled;
        private static string sLogPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NativeHandsProbe.log");

        public static string LogPath { get { return sLogPath; } }

        // The prime may direct diagnostic output into a test-only location.
        public static void SetLogPath(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            sLogPath = path;
        }

        public static void Log(string message)
        {
            try
            {
                File.AppendAllText(sLogPath, DateTime.UtcNow.ToString("u") +
                    " [NativeHands] " + message + Environment.NewLine);
            }
            catch { } // Diagnostics must never crash the game.
        }

        // Source-compatible with an independent IL hook after RenderScene:
        // call NativeGeometryProbe.OnRender(game). NO production changes here.
        public static void OnRender(object game)
        {
          try
          {
            Avatar avatar;
            GraphicsDevice device;
            string reason;
            if (!TryResolve(game, out avatar, out device, out reason))
            {
                if (!sResolveFailureLogged || sLastResolveFailure != reason)
                {
                    sResolveFailureLogged = true;
                    sLastResolveFailure = reason;
                    Log("Resolve: " + reason);
                }
                return;
            }
            sResolveFailureLogged = false;
            Item staff = StaffItem(avatar);
            Model staffModel = staff == null ? null : staff.Model;
            if (Object.ReferenceEquals(avatar, sLastAvatar) &&
                Object.ReferenceEquals(avatar.Model, sLastSkinnedModel) &&
                Object.ReferenceEquals(staffModel, sLastStaffModel) &&
                Object.ReferenceEquals(device, sLastDevice))
                return;

            sLastAvatar = avatar;
            sLastSkinnedModel = avatar.Model;
            sLastStaffModel = staffModel;
            sLastDevice = device;
            try { Log(Capture(avatar, device)); }
            catch (Exception error)
            {
                Log("Capture failed " + error.GetType().Name + ": " + error.Message);
            }
          }
          catch (Exception error)
          {
              Log("OnRender probe failed " + error.GetType().Name + ": " +
                  error.Message);
          }
        }

        public static void Reset()
        {
            sLastAvatar = null;
            sLastSkinnedModel = null;
            sLastStaffModel = null;
            sLastDevice = null;
            sResolveFailureLogged = false;
        }

        // Installed RuntimeHooks keeps the active local avatar in sAvatar,
        // private by design. This isolated diagnostic reads it reflectively.
        // Using the player's original Avatar.Model avoids a second Content.Load
        // and avoids changing the ownership/lifetime of the game resources.
        public static bool TryResolve(object game, out Avatar avatar,
            out GraphicsDevice device, out string reason)
        {
            avatar = null;
            device = null;
            reason = null;
            Magicka.Game actualGame = game as Magicka.Game;
            if (actualGame == null)
            {
                reason = "Draw target is not Magicka.Game";
                return false;
            }
            device = actualGame.GraphicsDevice;
            if (device == null || device.IsDisposed)
            {
                reason = "GraphicsDevice missing/disposed";
                return false;
            }
            try
            {
                if (sAvatarField == null || sHudEnabled == null)
                {
                    Type hookType = null;
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        hookType = assembly.GetType("MagickaFirstPerson.RuntimeHooks", false);
                        if (hookType != null) break;
                    }
                    if (hookType == null)
                    {
                        reason = "RuntimeHooks assembly is not loaded";
                        return false;
                    }
                    sAvatarField = hookType.GetField("sAvatar",
                        BindingFlags.NonPublic | BindingFlags.Static);
                    sHudEnabled = hookType.GetProperty("HudEnabled",
                        BindingFlags.Public | BindingFlags.Static);
                }
                if (sHudEnabled == null || !(bool)sHudEnabled.GetValue(null, null))
                {
                    reason = "FPS draw is inactive";
                    return false;
                }
                if (sAvatarField == null)
                {
                    reason = "Expected RuntimeHooks.sAvatar not found";
                    return false;
                }
                avatar = sAvatarField.GetValue(null) as Avatar;
                if (avatar == null || avatar.Model == null ||
                    avatar.AnimationController == null || avatar.Dead)
                {
                    reason = "Active player Avatar.Model/animation not initialized";
                    return false;
                }
                return true;
            }
            catch (Exception error)
            {
                reason = "Avatar reflection failed: " +
                    error.GetType().Name + ": " + error.Message;
                return false;
            }
        }

        public static Item StaffItem(Avatar avatar)
        {
            return EquippedItem(avatar, 1);
        }

        public static Item EquippedItem(Avatar avatar, int slot)
        {
            if (avatar == null || avatar.Equipment == null || slot < 0 ||
                avatar.Equipment.Length <= slot || avatar.Equipment[slot] == null)
                return null;
            return avatar.Equipment[slot].Item;
        }

        // The original joint field contains an actual skeleton index. No
        // string guessing (e.g. 'RightArm') is necessary for first trial.
        public static bool TryArmBoneNames(Avatar avatar, bool left,
            out string[] names, out string reason)
        {
            names = null;
            reason = null;
            if (avatar == null || avatar.Model == null)
            {
                reason = "Avatar.Model missing";
                return false;
            }
            FieldInfo jointField = typeof(Character).GetField(
                left ? "mLeftHandJoint" : "mRightHandJoint",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (jointField == null)
            {
                reason = "Character hand BindJoint private field unavailable";
                return false;
            }
            BindJoint joint = (BindJoint)jointField.GetValue(avatar);
            SkinnedModelBoneCollection skeleton = avatar.Model.SkeletonBones;
            if (joint.mIndex < 0 || joint.mIndex >= skeleton.Count)
            {
                reason = "Unbound native hand joint: " + joint.mIndex;
                return false;
            }
            SkinnedModelBone hand = skeleton[joint.mIndex];
            if (hand.Index != joint.mIndex)
            {
                reason = "Hand joint index/bone order mismatch";
                return false;
            }
            // Hand + two direct parents (forearm + upper arm) + all child
            // finger bones. If the rig topology differs, inspect probe log
            // and use an explicitly selected bone list instead.
            System.Collections.Generic.List<string> chosen =
                new System.Collections.Generic.List<string>();
            SkinnedModelBone next = hand;
              // Some rigs attach to an extra socket beyond the hand.
              int chainLength = hand.Name.EndsWith("Attach", StringComparison.OrdinalIgnoreCase) ? 4 : 3;
              for (int depth = 0; depth < chainLength && next != null; depth++)
            {
                chosen.Add(next.Name);
                next = next.Parent;
            }
            AddChildren(hand, chosen, 0);
            if (chosen.Count < 2)
            {
                reason = "Hand bone has insufficient parent chain";
                return false;
            }
            names = chosen.ToArray();
            return true;
        }

        private static void AddChildren(SkinnedModelBone bone,
            System.Collections.Generic.List<string> chosen, int depth)
        {
            if (depth > 8) return; // Broken hierarchy must not recurse forever.
            foreach (SkinnedModelBone child in bone.Children)
            {
                if (chosen.Contains(child.Name)) continue;
                chosen.Add(child.Name);
                AddChildren(child, chosen, depth + 1);
            }
        }

        public static string Capture(Avatar avatar, GraphicsDevice device)
        {
            StringBuilder sb = new StringBuilder(12288);
            sb.AppendLine("===== LIVE ORIGINAL AVATAR GEOMETRY / RENDER THREAD =====");
            sb.Append("UTC=").AppendLine(DateTime.UtcNow.ToString("u"));
            sb.Append("managedThread=").AppendLine(
                System.Threading.Thread.CurrentThread.ManagedThreadId.ToString());
            sb.Append("viewport=").Append(device.Viewport.Width).Append("x")
              .AppendLine(device.Viewport.Height.ToString());
            sb.Append("avatarModelRef=").Append(avatar.Model.GetHashCode())
              .Append(" actorOrientation=").AppendLine(
                avatar.GetOrientation().Translation.ToString());
            sb.Append("nativeLeftAttach=").AppendLine(
                avatar.GetLeftAttachOrientation().Translation.ToString());
            sb.Append("nativeRightAttach=").AppendLine(
                avatar.GetRightAttachOrientation().Translation.ToString());
            if (avatar.AnimationController.SkinnedBoneTransforms != null)
                sb.Append("skinTransformCount=").AppendLine(
                    avatar.AnimationController.SkinnedBoneTransforms.Length.ToString());

            SkinnedModel model = avatar.Model;
            sb.Append("skeletonBones=").AppendLine(model.SkeletonBones.Count.ToString());
            foreach (SkinnedModelBone bone in model.SkeletonBones)
            {
                sb.Append("  bone ").Append(bone.Index).Append(' ')
                  .Append(bone.Name).Append(" parent=")
                  .AppendLine(bone.Parent == null ? "<root>" :
                    bone.Parent.Index + ":" + bone.Parent.Name);
            }
            string[] armNames;
            string armReason;
            foreach (bool left in new bool[] { true, false })
            {
                if (TryArmBoneNames(avatar, left, out armNames, out armReason))
                    sb.Append(left ? "LEFT " : "RIGHT ")
                      .Append("jointBoneSubset=")
                      .AppendLine(string.Join("|", armNames));
                else
                    sb.Append(left ? "LEFT " : "RIGHT ").Append("blocked=")
                      .AppendLine(armReason);
            }
            if (model.Model == null)
                sb.AppendLine("Original XNAnimation SkinnedModel.Model is NULL");
            else
                AppendModel(sb, "AVATAR", model.Model, true);

            if (avatar.Equipment == null)
                sb.AppendLine("Avatar.Equipment is NULL");
            else for (int slot = 0; slot < 2 && slot < avatar.Equipment.Length; slot++)
            {
                Attachment attachment = avatar.Equipment[slot];
                Item item = attachment == null ? null : attachment.Item;
                sb.Append("ITEM[").Append(slot).Append("] attachBone=")
                  .Append(attachment == null ? -1 : attachment.AttachIndex)
                  .Append(" name=").Append(item == null ? "<null>" : item.Name)
                  .AppendLine();
                if (item == null) continue;
                sb.Append("itemWorld=").AppendLine(item.Transform.Translation.ToString());
                sb.Append("itemOrb=").AppendLine(item.AttachAbsoluteTransform.Translation.ToString());
                if (item.Model == null) sb.AppendLine("item.Model NULL");
                else AppendModel(sb, slot == 1 ? "STAFF" : "WEAPON", item.Model, true);
            }
            sb.AppendLine("===== END NATIVE GEOMETRY =====");
            return sb.ToString();
        }

        private static void AppendModel(StringBuilder sb, string label,
            Model model, bool trySkinReadback)
        {
            sb.Append(label).Append(" meshes=").AppendLine(model.Meshes.Count.ToString());
            foreach (ModelMesh mesh in model.Meshes)
            {
                sb.Append(label).Append(" mesh=").Append(mesh.Name)
                  .Append(" parts=").Append(mesh.MeshParts.Count)
                  .Append(" vbBytes=").Append(mesh.VertexBuffer == null ? 0 :
                    mesh.VertexBuffer.SizeInBytes)
                  .Append(" vbUsage=").Append(mesh.VertexBuffer == null ? "<null>" :
                    mesh.VertexBuffer.BufferUsage.ToString())
                  .Append(" ibBytes=").Append(mesh.IndexBuffer == null ? 0 :
                    mesh.IndexBuffer.SizeInBytes)
                  .AppendLine();
                foreach (ModelMeshPart part in mesh.MeshParts)
                {
                    sb.Append("  part vertexStride=").Append(part.VertexStride)
                      .Append(" streamOffset=").Append(part.StreamOffset)
                      .Append(" baseVertex=").Append(part.BaseVertex)
                      .Append(" startIndex=").Append(part.StartIndex)
                      .Append(" verts=").Append(part.NumVertices)
                      .Append(" triangles=").Append(part.PrimitiveCount)
                      .Append(" effect=").AppendLine(part.Effect == null ?
                          "<null>" : part.Effect.GetType().FullName);
                    SkinnedModelBasicEffect skinned =
                        part.Effect as SkinnedModelBasicEffect;
                    if (skinned != null)
                        sb.Append("    nativeSkinDiffuse0=").Append(
                            DescribeTexture(skinned.DiffuseMap0))
                          .Append(" diffuseEnabled=")
                          .Append(skinned.DiffuseMap0Enabled)
                          .Append(" diffuse1=").Append(DescribeTexture(skinned.DiffuseMap1))
                          .Append(" diffuse1Enabled=").Append(skinned.DiffuseMap1Enabled)
                          .Append(" diffuse1Alpha=").Append(skinned.Diffuse1Alpha)
                          .Append(" tint=").Append(skinned.TintColor)
                          .Append(" technique=").Append(skinned.ActiveTechnique)
                          .AppendLine();
                    RenderDeferredEffect itemEffect =
                        part.Effect as RenderDeferredEffect;
                    if (itemEffect != null)
                        sb.Append("    nativeItemDiffuse0=").Append(
                            DescribeTexture(itemEffect.DiffuseTexture0))
                          .Append(" color0=").Append(itemEffect.DiffuseColor0)
                          .Append(" alphaMask0=").Append(itemEffect.AlphaMask0Enabled)
                          .Append(" diffuse0AlphaOff=").Append(itemEffect.DiffuseTexture0AlphaDisabled)
                          .Append(" diffuse1=").Append(DescribeTexture(itemEffect.DiffuseTexture1))
                          .Append(" color1=").Append(itemEffect.DiffuseColor1)
                          .Append(" alphaMask1=").Append(itemEffect.AlphaMask1Enabled)
                          .Append(" diffuse1AlphaOff=").Append(itemEffect.DiffuseTexture1AlphaDisabled)
                          .AppendLine();
                    if (part.VertexDeclaration == null) continue;
                    foreach (VertexElement e in part.VertexDeclaration.GetVertexElements())
                        sb.Append("    element ").Append(e.VertexElementUsage)
                          .Append('[').Append(e.UsageIndex).Append("] offset=")
                          .Append(e.Offset).Append(" format=")
                          .AppendLine(e.VertexElementFormat.ToString());
                }
                // One bounded readback per model mesh, on the actual render thread.
                if (trySkinReadback && mesh.VertexBuffer != null)
                    AppendReadback(sb, label + ".VB", mesh.VertexBuffer);
                if (trySkinReadback && mesh.IndexBuffer != null)
                    AppendReadback(sb, label + ".IB", mesh.IndexBuffer);
            }
        }

        private static string DescribeTexture(Texture2D texture)
        {
            if (texture == null) return "<null>";
            return texture.Width + "x" + texture.Height +
                " format=" + texture.Format + " disposed=" + texture.IsDisposed;
        }

        private static void AppendReadback(StringBuilder sb, string label,
            VertexBuffer buffer)
        {
            if (buffer.SizeInBytes <= 0 || buffer.SizeInBytes > 8 * 1024 * 1024)
            {
                sb.Append(label).AppendLine(" READBACK SKIPPED: size invalid/over 8MiB");
                return;
            }
            try
            {
                byte[] bytes = new byte[buffer.SizeInBytes];
                buffer.GetData<byte>(bytes);
                int sample = Math.Min(bytes.Length, 32);
                sb.Append(label).Append(" GETDATA=OK bytes=")
                  .Append(bytes.Length).Append(" first32=")
                  .AppendLine(BitConverter.ToString(bytes, 0, sample));
            }
            catch (Exception error)
            {
                sb.Append(label).Append(" GETDATA=FAILED ")
                  .Append(error.GetType().FullName).Append(": ")
                  .AppendLine(error.Message);
            }
        }

        private static void AppendReadback(StringBuilder sb, string label,
            IndexBuffer buffer)
        {
            if (buffer.SizeInBytes <= 0 || buffer.SizeInBytes > 8 * 1024 * 1024)
            {
                sb.Append(label).AppendLine(" READBACK SKIPPED: size invalid/over 8MiB");
                return;
            }
            try
            {
                if (buffer.IndexElementSize == IndexElementSize.SixteenBits)
                {
                    short[] indices = new short[buffer.SizeInBytes / 2];
                    buffer.GetData<short>(indices);
                    sb.Append(label).Append(" GETDATA=OK ushortCount=")
                      .AppendLine(indices.Length.ToString());
                }
                else
                {
                    int[] indices = new int[buffer.SizeInBytes / 4];
                    buffer.GetData<int>(indices);
                    sb.Append(label).Append(" GETDATA=OK intCount=")
                      .AppendLine(indices.Length.ToString());
                }
            }
            catch (Exception error)
            {
                sb.Append(label).Append(" GETDATA=FAILED ")
                  .Append(error.GetType().FullName).Append(": ")
                  .AppendLine(error.Message);
            }
        }
    }
}
