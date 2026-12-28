'use strict';
// Window-only QA monitor. No desktop/audio input, network, or permanent recording.
// node watch-magicka.js <stage PID> <HWND> <existing output dir>
// Write "name [seconds ago]" to request.txt for a PNG + timeline, or "stop".
const fs = require('node:fs');
const path = require('node:path');
const { spawn, spawnSync } = require('node:child_process');
const [pid, hwnd, dir] = process.argv.slice(2);
if (![pid, hwnd].every(v => /^[1-9]\d*$/.test(v)) || !fs.statSync(dir).isDirectory())
  throw Error('Expected PID, HWND and output directory');
const check = spawnSync('powershell.exe', ['-NoProfile', '-Command',
  `$g=Get-Process -Id ${pid} -ErrorAction Stop; if($g.ProcessName -ne 'Magicka' -or $g.MainWindowHandle.ToInt64() -ne ${hwnd}){exit 1}`],
  { windowsHide: true });
if (check.status !== 0) throw Error('Not the Magicka game window');
const w = 800, h = 450, fps = 4;
const size = w*h*3, ring = [];
const filter = 'gfxcapture=hwnd='+hwnd+':capture_cursor=0:max_framerate='+fps+',hwdownload,format=bgra';
const ff = spawn('ffmpeg', ['-loglevel','error','-nostdin','-f','lavfi','-i',filter,
  '-an','-vf',`scale=${w}:${h}:flags=area`,'-pix_fmt','rgb24','-fps_mode','passthrough',
  '-f','rawvideo','pipe:1'], { windowsHide:true, stdio:['ignore','pipe','inherit'] });
let frame = Buffer.allocUnsafe(size), offset = 0;
ff.stdout.on('data', chunk => {
  for (let p = 0; p < chunk.length;) {
    const n = Math.min(size-offset,chunk.length-p);
    chunk.copy(frame,offset,p,p+n);
    offset += n; p += n;
    if (offset !== size) continue;
    // Sample the central field, excluding the HUD and borders.
    let sum=0, black=0, dark=0, count=0;
    for (let y=60;y<370;y+=3) for (let x=100;x<700;x+=3) {
      const i=3*(y*w+x);
      const l=(77*frame[i]+150*frame[i+1]+29*frame[i+2])>>8;
      sum+=l; black+=l<=3; dark+=l<24; count++;
    }
    const pct = n => +(100*n/count).toFixed(2);
    ring.push({frame,ms:Date.now(),mean:+(sum/count).toFixed(2),black:pct(black),dark:pct(dark)});
    if(ring.length>fps*12) ring.shift();
    frame=Buffer.allocUnsafe(size); offset=0;
  }
});
const file = name => path.join(dir,name);
const timer = setInterval(() => {
  try { process.kill(+pid,0); } catch { ff.kill(); return; }
  const request = file('request.txt');
  if (!fs.existsSync(request)) return;
  const [name,ago='0'] = fs.readFileSync(request,'utf8').trim().split(/\s+/);
  if(name === 'stop') {ff.kill();return;}
  if (!ring.length || !/^[a-zA-Z0-9_-]+$/.test(name) || !Number.isFinite(+ago)) return;
  const target=Date.now()-1000*Number(ago);
  const best=ring.reduce((a,b)=>Math.abs(a.ms-target)<Math.abs(b.ms-target)?a:b);
  const timeline=ring.map(({frame,...sample})=>sample);
  if(name !== 'stats') {
    const result=spawnSync('ffmpeg',['-loglevel','error','-nostdin','-f','rawvideo','-s',w+'x'+h,
      '-pix_fmt','rgb24','-i','pipe:0','-frames:v','1','-y',file(name+'.png')],
      {input:best.frame, windowsHide:true});
    if (result.status !== 0) throw Error('Cannot save selected frame');
  }
  fs.writeFileSync(file(name+'.json'),JSON.stringify({pid:+pid,chosen:best.ms,timeline}));
  fs.unlinkSync(request);
},100);
ff.on('close',code=>{clearInterval(timer); process.exitCode=code||0;});
process.on('exit',()=>{if(ff.exitCode===null)ff.kill();});
