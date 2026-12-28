namespace MagickaFirstPerson
{
    internal static class LocomotionOwnership
    {
        internal static bool NativeOwns(bool scripted, bool hypnotized, bool feared,
            bool panicking, bool stumbling, bool charmed)
        {
            return scripted || hypnotized || feared || panicking || stumbling || charmed;
        }
    }
}
