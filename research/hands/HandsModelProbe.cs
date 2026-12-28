// Offline source-only diagnostic helper for an eventual first-person mod.
// Compile into the mod only if it is useful. Does not hook or change Magicka.
using System;
using System.Text;
using Magicka.GameLogic.Entities;
using Microsoft.Xna.Framework.Graphics;
using XNAnimation;

namespace FirstPersonMod.Research.Hands
{
    public static class HandsModelProbe
    {
        // Call from an initialized local Avatar while it is safe to inspect
        // graphics objects. Returns diagnostics to the caller; no disk writes.
        public static string Describe(Character character)
        {
            StringBuilder sb = new StringBuilder();
            if (character == null || character.Model == null)
            {
                return "No initialized Character/SkinnedModel";
            }

            SkinnedModel model = character.Model;
            sb.AppendLine("Original skinned model:");
            sb.Append("Skeleton bones: ").AppendLine(model.SkeletonBones.Count.ToString());
            foreach (SkinnedModelBone bone in model.SkeletonBones)
            {
                sb.Append("  bone ").Append(bone.Index).Append(' ')
                  .AppendLine(bone.Name);
            }

            if (character.AnimationController != null &&
                character.AnimationController.SkinnedBoneTransforms != null)
            {
                sb.Append("Active skin matrices: ")
                  .AppendLine(character.AnimationController.SkinnedBoneTransforms.Length.ToString());
            }

            foreach (ModelMesh mesh in model.Model.Meshes)
            {
                sb.Append("Mesh: ").Append(mesh.Name)
                  .Append(" parts=").AppendLine(mesh.MeshParts.Count.ToString());
                foreach (ModelMeshPart part in mesh.MeshParts)
                {
                    sb.Append("  vertices=").Append(part.NumVertices)
                      .Append(" triangles=").Append(part.PrimitiveCount)
                      .Append(" baseVertex=").Append(part.BaseVertex)
                      .Append(" startIndex=").Append(part.StartIndex)
                      .Append(" stride=").Append(part.VertexStride)
                      .Append(" effect=").AppendLine(part.Effect == null
                          ? "<null>" : part.Effect.GetType().FullName);

                    if (part.VertexDeclaration != null)
                    {
                        foreach (VertexElement element in part.VertexDeclaration.GetVertexElements())
                        {
                            sb.Append("    offset=").Append(element.Offset)
                              .Append(" format=").Append(element.VertexElementFormat)
                              .Append(" usage=").Append(element.VertexElementUsage)
                              .Append(" usageIndex=").AppendLine(element.UsageIndex.ToString());
                        }
                    }
                }
            }

            // The original engine exposes both hand attachment transforms.
            // Their absolute values should be captured by the caller once the
            // avatar has finished initialization/its animation has updated.
            sb.Append("Right-hand attach: ")
              .AppendLine(character.GetRightAttachOrientation().Translation.ToString());
            sb.Append("Left-hand attach: ")
              .AppendLine(character.GetLeftAttachOrientation().Translation.ToString());
            return sb.ToString();
        }
    }
}
