const fs=require('fs'); const vm=require('vm');
const script=fs.readFileSync(require('path').join(__dirname,'atlas.html'),'utf-8').split('<script>')[1].split('</script>')[0];
let ctx=new Proxy({}, {get(_,key){return (...args)=>{for(const x of args){if(typeof x==='number'&&!Number.isFinite(x))throw Error(key+' '+x)}}}});
function el(){return {clientWidth:840,clientHeight:670,children:[],textContent:'',value:'',checked:true,style:{},add(x){this.children.push(x);if(this.children.length==1)this.value=x.value},replaceChildren(...args){this.children=args},append(...args){this.children.push(...args)},setAttribute(){},getContext(){return ctx},scrollIntoView(){}}}
const ids={};const document={getElementById(key){if(!ids[key])ids[key]=el();return ids[key]},createElement:el}; function Option(text,value){return {text,value}}
class Path2D {
  moveTo(x,y){ctx.moveTo(x,y)}
  lineTo(x,y){ctx.lineTo(x,y)}
  closePath(){ctx.closePath()}
}
const app=vm.createContext({document,window:{devicePixelRatio:1.75,location:{hash:'#md_s3S'}},Option,Path2D});
vm.runInContext(script,app);
const maps=vm.runInContext('maps',app);
if(maps.length!==60||vm.runInContext('scene.name',app)!=='md_s3s')throw Error('chapter coverage or case-insensitive link');
let pins=0,labels=0,tris=0,links=0,checkpoints=0;
for(let i=0;i<maps.length;i++){
  const s=maps[i];
  ids.scene.value=i;ids.scene.onchange();app.window.onhashchange();
  if(ids.heading.textContent!==s.title||!ids.list.children.length)throw Error(s.name+' switch');
  ids.fit.onclick();ids.larger.onclick();ids.smaller.onclick();
  labels+=ids.list.children.length;tris+=s.nav.length;
  for(const key of [s.name==='ew_s4'?'starta0':s.name==='wc2_s1'?'loop0':'start0',...s.transitions.flatMap(t=>[...t.areas,...t.cleared]),...s.checkpoints]){
    ids.search.value=key;ids.search.oninput();
    const item=ids.list.children.find(b=>b.marker.key===key);
    if(!item)throw Error(s.name+' search '+key);
    item.onclick();
    if(!ids.detailPos.textContent.startsWith('X '))throw Error(s.name+' select');
  }
  for(const link of ids.destinations.children){
    if(link.href){
      const [dest,anchor]=link.href.slice(1).split('/');
      const dst=maps.find(m=>m.name===dest);
      if(!dst||anchor&&!dst.entries.some(e=>e.key.toLowerCase()===decodeURIComponent(anchor).toLowerCase()))throw Error(s.name+' broken link '+link.href);
    }
    links++;
  }
  checkpoints+=s.checkpoints.length;
  ids.search.value='';ids.all.checked=true;ids.all.onchange();pins+=ids.list.children.length;
  if(ids.list.children.length!==s.entries.length)throw Error(s.name+' full list');
}
for(const fragment of ['wc2_s1/loop0','sw_s5/spawn_villager0','bf_s3/poi_gatecontrol','ew_s4/starta0','ru_s2/upper0','ew2_s1/move_0','wc_s4/NavMesh%20%2365']){
  app.window.location.hash='#'+fragment;app.window.onhashchange();
  if(vm.runInContext('chosen?.key',app)!==decodeURIComponent(fragment.split('/')[1]))throw Error('broken anchor '+fragment);
}
console.log({scenes:maps.length,pins,labels,tris,links,checkpoints});
