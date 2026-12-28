using System;
using MagickaFirstPerson;

// Compiled WITH the unchanged SceneEnclosureSource.cs into this research
// directory, so it exercises the implementation, not a text regex or mock.
internal static class GeometryGateRegression
{
    private static void Require(bool condition, string why)
    {
        if (!condition) throw new Exception("FAIL " + why);
    }
    private static void Main(string[] args)
    {
        Require(!SceneEnclosureSource.HasApprovedOverlay("wc_s1"), "wc_s1 quarantine");
        Require(!SceneEnclosureSource.HasApprovedOverlay("WC_S1"), "case-insensitive quarantine");
        Require(!SceneEnclosureSource.HasApprovedOverlay(null), "null scene must fail");
        Require(!SceneEnclosureSource.HasApprovedOverlay(""), "empty scene must fail");
        Require(!SceneEnclosureSource.HasApprovedOverlay("wc_s2"), "other offline room is unapproved");
        Require(!SceneEnclosureSource.HasApprovedOverlay("havindr_s2"), "offline room cannot bypass native shader proof");
        Require(args.Length == 1, "pass game root");
        string gameRoot = args[0];
        Require(SceneEnclosureSource.Matches(gameRoot, "Content/Levels", "WizardCastle/wc_s1",
            "Content/Levels/WizardCastle/wc_s1.xnb"), "source binding matches real original XNB");
        Require(!SceneEnclosureSource.Matches(gameRoot, "Content/Levels", "WizardCastle/wc_s1",
            "Content/Levels/WizardCastle/wc_s2.xnb"), "wrong source rejected");
        Require(!SceneEnclosureSource.Matches(gameRoot, "Content/Levels", "WizardCastle/wc_s1",
            "Content/Levels/Mines/mi_s2.xnb"), "cross-level source rejected");
        Console.WriteLine("PASS_R7_SOURCE_GATE_REGRESSION_10_ASSERTIONS");
    }
}
