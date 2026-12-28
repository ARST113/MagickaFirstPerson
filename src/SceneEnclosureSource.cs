using System;
using System.IO;

namespace MagickaFirstPerson
{
    internal static class SceneEnclosureSource
    {
        // Every published enclosure is currently an OFFLINE Blender asset,
        // with no native render/depth opacity and collision/gameplay proof.
        // wc_s1 additionally produced wall and floor regressions in live QA.
        // Keep the allowlist empty until independent source-bound geometry,
        // native pass and gameplay evidence authorizes each individual scene.
        // This also protects accidental reconstructed_ceilings=true staging.
        internal static bool HasApprovedOverlay(string sceneName)
        {
            if (String.IsNullOrEmpty(sceneName)) return false;
            return false;
        }

        internal static bool Matches(string baseDirectory, string contentRoot,
            string modelAsset, string recordedSource)
        {
            if (String.IsNullOrEmpty(modelAsset) || String.IsNullOrEmpty(recordedSource)) return false;
            string assetRoot = Path.Combine(baseDirectory, contentRoot ?? String.Empty);
            string actual = Path.GetFullPath(Path.ChangeExtension(Path.Combine(assetRoot, modelAsset), ".xnb"));
            string recorded = Path.GetFullPath(Path.Combine(baseDirectory, recordedSource.Replace('/', Path.DirectorySeparatorChar)));
            return String.Equals(actual, recorded, StringComparison.OrdinalIgnoreCase);
        }
    }
}
