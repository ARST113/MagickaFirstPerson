"""Read local level XML and previously captured frames only."""
import ctypes
from pathlib import Path
import xml.etree.ElementTree as ET
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]
ROOMS = PROJECT.parent / "Content" / "Levels" / "Swamp"
CAPTURES = HERE.parent / "r13_run" / "live-34864"


def trigger_id(name):
    """Magicka.Helper.GetHashCodeCustom on a lowercased trigger name."""
    data = name.lower().encode("utf-16le")
    acc = [352654597, 352654597]
    int32 = ctypes.c_int32
    for i in range(0, len(data), 4):
        k = i // 4 % 2
        n = acc[k]
        acc[k] = int32((33*n + (n >> 27)) ^ int.from_bytes(data[i:i + 4], "little")).value
    return int32(acc[0] + 1566083941 * acc[1]).value


key = trigger_id("lightning")
assert key == -1308833696 and str(key) in (HERE / "Weather.diff").read_text()
print("Trigger ID", key)
for name, delays in (("sw_s6", [8, 5, 3, 0.5]), ("sw_s7BF", [12, 8, 5, 1])):
    tree = ET.parse(ROOMS / (name + ".xml")).getroot()
    assert tree.findtext("model") == name and tree.findtext("Indoor") == "true"
    (trigger,) = [t for t in tree.iter("trigger") if trigger_id(t.get("id", "")) == key]
    assert trigger.get("repeat") == "true" and trigger.get("autorun") == "false"
    (flash,) = tree.iter("flash")
    assert flash is trigger.find("then/flash") and float(flash.get("duration")) == 0.25
    (sound,) = list(trigger.iter("playSound"))
    assert sound.get("cue") == "Misc/misc_thunderclap" and float(sound.get("delay")) == .5
    assert not list(trigger.iter("enableLight")) and not list(trigger.iter("disableLight"))
    again = [float(t.get("delay")) for t in trigger.iter("executeTrigger") if t.get("trigger") == "lightning"]
    assert again == delays
    print(name, "PASS singleton 250 ms lightning, no lamps, thunderclap at 500 ms, repeats", again)
for i in [12, 13, 14]:
    path = CAPTURES / ("castleO%d.png" % i)
    with Image.open(path) as im:
        rgb = np.asarray(im.convert("RGB"))
    y = rgb @ np.array([.2126, .7152, .0722])
    white = rgb.min(axis=2)
    print("%s   %dx%d  Yavg=%.2f/255  all RGB>=245: %.2f%%  pure white: %.2f%%"
          % (path.name, rgb.shape[1], rgb.shape[0], y.mean(),
             (white >= 245).mean()*100, (white == 255).mean()*100))
for fps in (30,60,120):
    peak = .75 * (1 - 4/fps)
    print("%d Hz first tick with dt=1/fps: additive input %.3f => %.4f, still 250 ms" % (fps, peak, .1 * peak))
