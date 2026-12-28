using System;
using MagickaFirstPerson;
class InputPolicyTests
{
    static int assertions;
    static void Equal(int expected, int actual, string name)
    {
        assertions++;
        if (expected != actual) throw new Exception(name + ": expected " + expected + ", got " + actual);
    }
    static void Main()
    {
        RelativeMouseInput input = new RelativeMouseInput();
        int x, y;
        // Acquisition and resizing discard the absolute pointer position.
        input.Sample(50, 60, 640, 360, true);
        input.SetRecenterResult(800, 450); // XNA/window DPI conversion readback.
        input.Consume(out x, out y); Equal(0, x, "acquisition x"); Equal(0, y, "acquisition y");
        for (int n = 0; n < 120; n++) input.Sample(800, 450, 640, 360, true);
        input.Consume(out x, out y); Equal(0, x, "DPI stationary yaw"); Equal(0, y, "DPI stationary pitch");
        // Several render frames may precede one simulation tick. Consume once.
        input.Sample(812, 447, 640, 360, true);
        input.Sample(807, 454, 640, 360, true);
        input.Consume(out x, out y); Equal(19, x, "accumulate x"); Equal(1, y, "accumulate y");
        input.Consume(out x, out y); Equal(0, x, "no replay x"); Equal(0, y, "no replay y");
        input.Sample(1000, 900, 960, 540, true);
        input.SetRecenterResult(960, 540);
        input.Consume(out x, out y); Equal(0, x, "resize discards x"); Equal(0, y, "resize discards y");
        input.Sample(987, 560, 960, 540, true);
        input.Sample(100, 100, 960, 540, false);
        input.Consume(out x, out y); Equal(0, x, "focus loss drops pending x"); Equal(0, y, "focus loss drops pending y");
        input.Sample(1400, 100, 960, 540, true);
        input.SetRecenterResult(960, 540);
        input.Consume(out x, out y); Equal(0, x, "focus reacquire x"); Equal(0, y, "focus reacquire y");
        Console.WriteLine("PASS: " + assertions + " relative-mouse regression assertions");
    }
}
