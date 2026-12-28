// Offline behavioral regression tests. No game launch or graphics device.
// Uninitialized native objects are ONLY used in this disposable test process.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;
using FirstPersonMod.Research.WeaponViewmodel;

internal static class WeaponWorldRenderGateTests
{
    private static int sChecks;

    private static T Allocate<T>() where T : class
    {
        return (T)FormatterServices.GetUninitializedObject(typeof(T));
    }

    private static void Assert(bool condition, string message)
    {
        sChecks++;
        if (!condition) throw new Exception("ASSERT FAIL: " + message);
    }

    private static void SetAttached(Item item, bool value)
    {
        FieldInfo field = typeof(Item).GetField("mAttached",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException("Item.mAttached");
        field.SetValue(item, value);
    }

    private static void SetAnimationDetached(Item item, bool value)
    {
        FieldInfo field = typeof(Item).GetField("mAnimationDetached",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException("Item.mAnimationDetached");
        field.SetValue(item, value);
    }

    private static void SetEquipment(Avatar avatar, Attachment[] attachments)
    {
        FieldInfo field = typeof(Character).GetField("mEquipment",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException("Character.mEquipment");
        field.SetValue(avatar, attachments);
    }

    private static Assembly ResolveNative(object sender, ResolveEventArgs args)
    {
        string name = new AssemblyName(args.Name).Name;
        string path = Path.Combine(Environment.CurrentDirectory,
            name + (name == "Magicka" ? ".exe" : ".dll"));
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }

    // Main deliberately has no native-assembly typed locals. Install the
    // loader before JIT-compiling Run(), which requires the game assemblies.
    public static int Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveNative;
        return Run();
    }

    private static int Run()
    {
        try
        {
            Avatar player = Allocate<Avatar>();
            Avatar remote = Allocate<Avatar>();
            Item staff = Allocate<Item>();
            Item weapon = Allocate<Item>();
            Item thrown = Allocate<Item>();
            Item ground = Allocate<Item>();
            Item remoteStaff = Allocate<Item>();
            Item replacement = Allocate<Item>();
            Attachment staffSlot = Allocate<Attachment>();
            Attachment weaponSlot = Allocate<Attachment>();
            Attachment thrownSlot = Allocate<Attachment>();
            Attachment remoteSlot = Allocate<Attachment>();

            staff.Owner = player;
            weapon.Owner = player;
            thrown.Owner = player;
            ground.Owner = player;
            remoteStaff.Owner = remote;
            replacement.Owner = player;
            SetAttached(staff, true);
            SetAttached(weapon, true);
            SetAttached(thrown, true);
            SetAttached(remoteStaff, true);
            SetAttached(replacement, true);
            SetAttached(ground, false);
            SetAnimationDetached(thrown, true);
            staffSlot.Item = staff;
            weaponSlot.Item = weapon;
            thrownSlot.Item = thrown;
            remoteSlot.Item = remoteStaff;
            SetEquipment(player, new Attachment[] {weaponSlot, staffSlot, thrownSlot});
            SetEquipment(remote, new Attachment[] {remoteSlot});

            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(staff),
                "No suppression outside first-person session");
            object sceneOne = new object();
            WeaponWorldRenderGate.ObserveFrame(sceneOne, player, true);
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(staff),
                "Foreground replacement unverified: world item must remain");
            WeaponWorldRenderGate.SetNativeViewmodelVerified(true);
            Assert(WeaponWorldRenderGate.SuppressWorldMesh(staff), "Staff hidden");
            Assert(WeaponWorldRenderGate.SuppressWorldMesh(weapon), "Weapon hidden");
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(thrown),
                "Animation-detached projectile remains visible");
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(ground),
                "Dropped world pickup remains visible");
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(remoteStaff),
                "Remote avatar item remains visible");
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(new object()),
                "Unrelated world entity remains visible");

            // Item swap invalidates identity without changing its former owner.
            staffSlot.Item = replacement;
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(staff),
                "Old item after swap remains visible");
            Assert(WeaponWorldRenderGate.SuppressWorldMesh(replacement),
                "Replacement in equipment slot becomes hidden");

            // RuntimeHooks.TryGetPlayer stops resolving avatars on death.
            player.mDead = true;
            WeaponWorldRenderGate.ObserveFrame(sceneOne, null, true);
            Assert(WeaponWorldRenderGate.SuppressWorldMesh(replacement),
                "Dead owner retained until session release");
            Assert(!WeaponWorldRenderGate.MayRenderViewmodel(player),
                "Viewmodel must disappear on death");

            WeaponWorldRenderGate.ObserveFrame(new object(), null, true);
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(replacement),
                "Scene switch clears dead owner");
            player.mDead = false;
            WeaponWorldRenderGate.ObserveFrame(sceneOne, player, true);
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(replacement),
                "Scene switch also invalidates native viewmodel proof");
            Assert(WeaponWorldRenderGate.MayRenderViewmodel(player),
                "Viewmodel restored for living owner");
            WeaponWorldRenderGate.SetNativeViewmodelVerified(true);
            WeaponWorldRenderGate.ObserveFrame(sceneOne, null, false);
            Assert(!WeaponWorldRenderGate.SuppressWorldMesh(replacement),
                "F8 FPS release restores native rendering");
            Console.WriteLine("PASS native item visibility scenarios=" + sChecks);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
