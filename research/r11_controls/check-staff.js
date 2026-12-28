// Regression for the cyan crystal of staff_basic in the first bridge clip.
// The lower band excludes spell icons. Use only with a matched scene and
// pitch, and cross-check the actual pictures for fire and other cyan effects.
'use strict';
const { spawn } = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');
const clip = process.argv[2];
if (!clip || !fs.existsSync(clip)) throw Error('Expected path to an MP4');
const w = 640, h = 360;
const video = spawn('ffmpeg', ['-nostdin','-v','error','-i',clip,'-an',
    '-vf','scale=640:360:flags=area','-f','rawvideo','-pix_fmt','rgb24','-'],
    { windowsHide:true, stdio:['ignore','pipe','inherit'] });
let frame = Buffer.alloc(w*h*3), filled = 0, number = 0, lower = 0, double = 0, upper = 0;
const rows = ['frame,main_cyan,bottom_cyan,main_x,main_y,fire_distance_px'];
function measure() {
    let a=0, b=0, sx=0, sy=0;
    for (let y=25;y<356;y++) for (let x=136;x<490;x++) {
        const i=(y*w+x)*3;
        if (frame[i+2]>208 && frame[i+1]>108 && frame[i]<78) {
            if (y>=252) b++;
            else if (x<315) { a++; sx+=x; sy+=y; }
        }
    }
    if (b>38) lower++;
    if (a>38) upper++;
    if (a>38 && b>38) double++;
    let cx=a?Math.round(sx/a):0, cy=a?Math.round(sy/a):0, closest=Infinity;
    // Exclude warm golden staff edges by looking for the bright flame core.
    if (a>38) for (let y=30;y<h;y++) for(let x=138;x<445;x++) {
        const i=(y*w+x)*3;
        if (frame[i]>246 && frame[i+1]>224 && frame[i+2]>155)
            closest=Math.min(closest,(x-cx)*(x-cx)+(y-cy)*(y-cy));
    }
    const dist = isFinite(closest) ? Math.round(Math.sqrt(closest)) : '';
    rows.push([number++,a,b,cx,cy,dist].join(','));
}
video.stdout.on('data', chunk => {
    for (let start=0; start<chunk.length;) {
        let n=Math.min(frame.length-filled,chunk.length-start);
        chunk.copy(frame,filled,start,start+n);
        start+=n; filled+=n;
        if (filled===frame.length) { measure(); filled=0; }
    }
});
video.on('close',code => {
    if (code || filled || !number) throw Error('Incomplete video');
    let file=path.join(path.dirname(clip),path.parse(clip).name+'-staff.csv');
    fs.writeFileSync(file,rows.join('\n')+'\n');
    console.log(JSON.stringify({frames:number,main:upper,lower,both:double}));
});
