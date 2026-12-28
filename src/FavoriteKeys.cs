using System;
using System.IO;
using System.Globalization;
using System.Text;

namespace MagickaFirstPerson
{
    // One new press chooses a recipe. The wheel owns the pointer through
    // release, even when Shift goes up first. Saving always needs two keys.
    internal sealed class FavoriteKeys
    {
        internal const string Names = "TYHJB";
        private int held, direction;
        private bool armed, open, cancelled, writing, viaN;
        private double x,y;
        internal volatile int View;
        internal int Request;
        internal bool Store;

        internal void Reset()
        {
            armed = open = cancelled = writing = viaN = false;
            held = View = 0;
            Request = -1;
        }

        private void Aim(int dx, int dy)
        {
            x += dx; y += dy;
            double radius = Math.Sqrt(x*x+y*y);
            if (radius > 86.0) { x *= 86.0/radius; y *= 86.0/radius; }
            if (radius < (direction < 0 ? 21 : 13)) { direction = -1; return; }
            double a = Math.Atan2(x,-y)*2.0/Math.PI;
            if (direction >= 0)
            {
                double d = Math.Abs(a-direction);
                if (Math.Min(d,4.0-d)<.58) return;
            }
            direction = ((int)Math.Floor(a+.5)) & 3;
        }

        // bits 0..4 = T/Y/H/J/B, bit 5 = N, bit 6 = X or mouse4
        internal bool Poll(int raw, bool shift, bool blocked, bool cancel,
            bool nonempty, int dx, int dy)
        {
            Store = false;
            Request = -1;
            View = 0;
            int pressed = raw & ~held;
            held = raw;
            if (!armed)
            {
                armed = raw == 0;
                return false;
            }
            if (!open && !blocked && !cancel && ((pressed & 32)!=0 || (shift && (pressed & 64)!=0)))
            {
                open = true;
                cancelled = false;
                viaN = (pressed & 32)!=0;
                writing = nonempty;
                direction = -1;
                x = y = 0;
                dx = dy = 0;
            }
            int buttons = pressed & 31;
            int slot = -1;
            for (int i=0; i<5; ++i) if (buttons == (1 << i)) slot=i;
            if (!open)
            {
                if (!blocked && !cancel && (raw & 96)==0) Request=slot;
                return false;
            }
            bool down = (raw & (viaN ? 32 : 64))!=0;
            if (cancel || blocked || nonempty != writing) cancelled = true;
            if (!cancelled)
            {
                if (writing && viaN && down && slot>=0 && slot<4)
                {
                    Request = slot;
                    Store = true;
                    cancelled = true;
                }
                else if (!writing)
                {
                    Aim(dx,dy);
                    if (!down) Request=direction;
                }
                if (down && !cancelled) View=(direction+2) | (writing ? 8 : 0);
            }
            open = down;
            return true;
        }
    }

    // Four values in the isolated mod folder. No save data or key macros.
    internal sealed class FavoriteBook
    {
        internal volatile int[] Slots = { 0x86599, 0x77777, 0x41118, 0x655aa };
        internal int Last;
        private readonly string file;
        internal FavoriteBook(string folder)
        {
            file = Path.Combine(folder,"FirstPersonFavorites.ini");
            try
            {
                if (!File.Exists(file) || new FileInfo(file).Length>2048) return;
                int[] next=(int[])Slots.Clone();
                foreach (string line in File.ReadAllLines(file))
                {
                    int i = line.Length==7 && line[1]=='=' ? FavoriteKeys.Names.IndexOf(line[0]) : -1;
                    int packed;
                    if (i>=0 && i<4 && Int32.TryParse(line.Substring(2), NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture, out packed) && SpellPreset.CanBuild(packed))
                        next[i]=packed;
                }
                Slots=next;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal bool Record(int i, int packed)
        {
            if (i<0 || i>=4 || !SpellPreset.CanBuild(packed)) return false;
            int[] next=(int[])Slots.Clone();
            next[i]=packed;
            string[] lines = new string[4];
            for (int k=0;k<4;++k)
                lines[k]=FavoriteKeys.Names[k]+"="+next[k].ToString("X5",CultureInfo.InvariantCulture);
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(tmp,lines,Encoding.ASCII);
                if (File.Exists(file)) File.Replace(tmp,file,null);
                else File.Move(tmp,file);
                Slots=next;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
