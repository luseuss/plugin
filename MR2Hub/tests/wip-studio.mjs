// Run with Node.js from any working directory. Simulates AE properties, not the AE renderer.
import fs from "node:fs";
import assert from "node:assert/strict";
const host=fs.readFileSync(new URL("../products/MR2WipStudio/jsx/host.jsx",import.meta.url),"utf8");
let sampleTime=.5;
let made=[], paths=[],removed=[],depth=0,fail=false;
class Prop {
  property(name){this.props??={};return this.props[name]??=new Prop()}
  addProperty(){this.numProperties=(this.numProperties||0)+1;return new Prop()}
  remove(){this.removed=true}
  setValue(v){this.value=v}
  set expression(s){
    if(!s.includes("createPath(")){
      this.at=t=>Function("thisComp","time","value",s.replace(";(true&&",";return (true&&"))({numLayers:3,layer:()=>({source:src,sourceTime:x=>x+src.workAreaStart})},t,this.value);
      return;
    }
    const result=Function("thisComp","time","createPath",s.replace(/createPath\(/,"return createPath("))(
      {numLayers:3,layer:()=>({source:src,sourceTime:t=>t-made.at(-1).layers.added[0].startTime})},sampleTime,(pts,a,b,closed)=>({pts,closed}));
    paths.push(result);
    this.expressionError=fail?"bad expression":"";
  }
}
class AVLayer extends Prop {
  constructor(index){super();Object.assign(this,{index,inPoint:0,outPoint:10,enabled:true,hasVideo:true,label:3,
    anchorPoint:{valueAtTime:()=>[5,5]}})}
  sourceRectAtTime(){return {left:-5,top:2,width:100,height:50}}
  toComp([x,y],t){return [10-y,2*x+t*10]}
  property(){return {property:()=>({isTimeVarying:true,numKeys:1,keyTime:()=>2.5})}}
}
class CompItem {
  constructor(name,w,h,pa,dur,fps){
    Object.assign(this,{name,width:w,height:h,pixelAspect:pa,duration:dur,frameRate:fps,frameDuration:1/fps});
    this.shapes=[];
    this.layers={added:[],add:source=>{let l=new Prop();l.source=source;this.layers.added.push(l);return l},addShape:()=>{let s=new Prop();this.shapes.push(s);return s}};
  }
  openInViewer(){}
  remove(){removed.push(this)}
}
const src=new CompItem("test",1200,600,1,10,25);
const a=new AVLayer(1),b=new AVLayer(2),c=new AVLayer(3);
b.nullLayer=true;b.enabled=false;c.threeDLayer=true;
Object.assign(src,{workAreaStart:2,workAreaDuration:3,numLayers:3,layer:i=>[a,b,c][i-1],selectedLayers:[a]});
const app={project:{activeItem:src,items:{addFolder:()=>new CompItem(),addComp:(...args)=>{
 const comp=new CompItem(...args); made.push(comp); return comp;
}}},beginUndoGroup(){depth++},endUndoGroup(){depth--}};
const render=Function("app","AVLayer","CompItem",host+";return mr2Wip")(app,AVLayer,CompItem);
assert.match(render(true,false,true,true,true,1.5,85,0,true,false,false,true,false),/완료.*2개.*2개.*1개/);
assert.equal(paths.length,24);
assert.equal(made[1].height,1200);
assert.equal(made[0].duration,3);
assert.equal(made[0].layers.added[0].startTime,-2);
assert.equal(made[1].layers.added[1].startTime,0);
assert.deepEqual(paths[12].pts,[[8,15],[8,215],[-42,215],[-42,15]]);
assert.deepEqual(paths[10].pts[0],[5,30]);
assert.equal(paths[10].closed,false);
paths=[];
assert.match(render(false,true,false,false,false,1,100),/완료/);
assert.equal(paths.length,1);
assert.equal(made.length,3);
fail=true;
assert.match(render(false,true,false,false,false,1,100),/bad expression/);
assert.equal(removed.length,2);
assert.equal(depth,0);
src.selectedLayers=[];
assert.match(render(false,true,false,false,false,1,100),/오류/);
assert.equal(src.layers.added.length,0);

// Independently compute a child rectangle in the parent's animated coordinate system.
fail=false;
src.selectedLayers=[a];a.parent=b;
a.toComp=([x,y],t)=>{
  const theta=(t-2)*Math.PI/2, u=20+2*(x-5), v=10+(y-5);
  return [300+u*Math.cos(theta)-v*Math.sin(theta),200+u*Math.sin(theta)+v*Math.cos(theta)];
};
function near(actual,expected){
  assert.equal(actual.length,expected.length);
  actual.forEach((v,i)=>assert.ok(Math.abs(v-expected[i])<1e-6,actual+' != '+expected));
}
const position=l=>l.property('ADBE Transform Group').property('ADBE Position').value;
for(const sec of [0,1,3-1/25]){
  paths=[];sampleTime=sec;src.time=2+sec;
  assert.match(render(true,true,true,true,true,1.5,85),/완료/);
  const [wip,compare]=made.slice(-2);
  near([wip.time,compare.time],[sec,sec]);
  const [upper,lower]=compare.layers.added;
  const base=wip.layers.added[0];
  for(const layer of [upper,lower,base]){
    assert.equal(layer.inPoint,0);assert.equal(layer.outPoint,3);
  }
  assert.equal(upper.source,src);assert.equal(lower.source,wip);assert.equal(base.source,src);
  near(position(upper),[600,300]);near(position(lower),[600,900]);near(position(base),[600,300]);
  assert.equal(sec-upper.startTime,sec-lower.startTime-base.startTime);
  assert.equal(sec-upper.startTime,2+sec);
  assert.equal(base.locked,true);
  for(const layer of [upper,lower,base])near(layer.property('ADBE Transform Group').property('ADBE Anchor Point').value,[600,300]);
  const first=a.toComp([-5,2],2+sec);
  near(paths[0].pts[0],first);
  if(sec===0)near(first,[300,207]);
  if(sec===1)near(first,[293,200]);
  for(const [i,xy] of [[1,[-5,2]],[2,[45,2]],[3,[95,2]],[4,[-5,27]],[5,[95,27]],[6,[-5,52]],[7,[45,52]],[8,[95,52]]]){
    const [left,,right]=paths[i].pts;
    near([(left[0]+right[0])/2,(left[1]+right[1])/2],a.toComp(xy,2+sec));
  }
  near(paths[9].pts[2],a.toComp([5,5],2+sec));
  near(paths[10].pts[0],a.toComp([5,5],2));
  near(paths[10].pts.at(-1),a.toComp([5,5],5-1/25));
}
assert.equal(depth,0);
paths=[];sampleTime=0;src.time=0;
assert.match(render(true,true,true,true,false,2,100,12,false),/완료/);
assert.equal(paths.length,9);
assert.equal(paths[0].pts[1][0]-paths[0].pts[0][0],12);
assert.equal(made.at(-1).time,0);
assert.match(render(true,true,false,false,false,2,100,12,false),/오류/);
assert.match(render(true,true,true,true,false,2,100,90,true),/오류/);
const fd=1001/30000;
Object.assign(src,{frameRate:1/fd,frameDuration:fd,workAreaStart:45*fd,workAreaDuration:90*fd});
a.inPoint=src.workAreaStart+2.5*fd;a.outPoint=src.workAreaStart+68.7*fd;
for(const frame of [3,68]){
  sampleTime=frame*fd;src.time=src.workAreaStart+sampleTime;paths=[];
  assert.match(render(true,true,true,true,true,1,100),/완료/);
  near(paths[0].pts[0],a.toComp([-5,2],src.time));
  near(paths[10].pts[0],a.toComp([5,5],48*fd));
  near(paths[10].pts.at(-1),a.toComp([5,5],113*fd));
  near([made.at(-1).time,made.at(-2).time],[sampleTime,sampleTime]);
}
assert.match(render(false,true,false,false,true,1,100,0,false),/완료/);
a.parent=null;
a.property=()=>({property:()=>({isTimeVarying:false,numKeys:0})});
assert.match(render(false,true,false,false,true,1,100,0,false),/표시할 이동 경로/);
assert.equal(src.layers.added.length,0);
assert.equal(depth,0);
console.log("PASS WIP mock tests: parent rotation, handles, anchor, work area and compare timing");

// Text and shape layers may not inherit AVLayer in the scripting runtime.
function graphic(index,kind){
 return {index,name:'Graphic '+index,matchName:kind,enabled:true,label:2,inPoint:0,outPoint:10,
  property:AVLayer.prototype.property,anchorPoint:{valueAtTime:()=>[0,0]},
  sourceRectAtTime:t=>({left:t,top:3,width:20,height:30}),toComp:([x,y],t)=>[x+10,y+t]};
}
const txt=graphic(1,'ADBE Text Layer'),vec=graphic(2,'ADBE Vector Layer');
const sub=new CompItem('Nested',400,240,1,10,25);
sub.numLayers=2;sub.layer=i=>[txt,vec][i-1];
const pre=new AVLayer(1);Object.assign(pre,{name:'Pre',source:sub,startTime:1,stretch:200,
 sourceTime:t=>(t-1)/2,toComp:([x,y],t)=>[100-2*y,200+2*x+t]});
const root2=new AVLayer(2);Object.assign(root2,{name:'Outer',source:sub,startTime:0,stretch:100,
 sourceTime:t=>t,toComp:([x,y])=>[x+500,y]});
Object.assign(src,{workAreaStart:2,workAreaDuration:3,frameDuration:.04,frameRate:25,time:3,
 numLayers:2,layer:i=>[pre,root2][i-1],selectedLayers:[pre]});
sampleTime=1;paths=[];
assert.match(render(false,true,true,true,true,1,100,10,true,false,false,true),/레이어 3개/);
near(paths[0].pts[0],[92,225]); // (11,4) in nested comp at t=1, rotated and scaled at root t=3
near(paths[9].pts[2],[98,223]);
near(paths[10].pts[0],[99,222]);
assert.equal(made.at(-1).shapes[0].name,'[1] Pre / [2] Graphic 2');
assert.match(render(false,false,false,false,false,1,100),/레이어 6개/);
assert.match(render(false,true,false,false,false,1,100,0,true,false,false,false),/레이어 1개/);
const deeper=new CompItem('Deep',200,100,1,10,25);
deeper.layer=()=>txt;deeper.numLayers=1;
const inner=new AVLayer(1);Object.assign(inner,{name:'Inner',source:deeper,startTime:.5,stretch:100,
 sourceTime:t=>t-.5,toComp:([x,y],t)=>[x+10*t,y+2]});
sub.layer=i=>[inner,vec][i-1];
txt.inPoint=.25;txt.outPoint=1.25;paths=[];
assert.match(render(false,true,false,false,false,1,100),/레이어 4개/);
near(paths[1].pts[0],[89,244]);
const childShape=made.at(-1).shapes[1];
near([childShape.inPoint,childShape.outPoint],[.5,2.5]);
sub.layer=i=>[txt,vec][i-1];
vec.enabled=false;txt.guideLayer=true;
let notes=render(false,true,false,false,false,1,100);
assert.match(notes,/Graphic 2.*눈 아이콘/);assert.match(notes,/Graphic 1.*가이드/);
assert.match(render(false,true,false,false,false,1,100,0,true,true,true,true),/레이어 3개/);
vec.enabled=true;txt.guideLayer=false;
txt.sourceRectAtTime=()=>{throw Error("failed bounds")};
notes=render(false,true,false,false,false,1,100);
assert.match(notes,/레이어 2개/);assert.match(notes,/Graphic 1.*failed bounds/);
assert.ok(made.at(-1).shapes[1].removed);
assert.equal(depth,0);
console.log('PASS text, shape, nested precomps, multiple instances, clipping, exclusions and partial failure');

txt.sourceRectAtTime=()=>({left:0,top:0,width:20,height:10});
pre.timeRemapEnabled=true;pre.sourceTime=t=>4-t;
pre.collapseTransformation=true;
notes=render(false,true,false,false,true,1,85);
assert.match(notes,/레이어 3개/);
assert.match(notes,/시간 재매핑/);
const alpha=made.at(-1).shapes[1].property('ADBE Transform Group').property('ADBE Opacity');
assert.equal(alpha.at(0),0);
assert.equal(alpha.at(1),85);
assert.equal(alpha.at(2),0);
pre.timeRemapEnabled=false;pre.stretch=-100;
assert.match(render(false,true,false,false,false,1,85),/레이어 3개/);
assert.equal(made.at(-1).shapes[1].property('ADBE Transform Group').property('ADBE Opacity').at(1),85);
console.log("PASS time remapping and reverse visibility");

// Tilted plane, animated camera, Z anchor. Screen projection must not leak depth into shape paths.
const card=graphic(1,'ADBE Text Layer');
Object.assign(card,{threeDLayer:true,containingComp:{activeCamera:{}},name:'3D title',
 anchorPoint:{valueAtTime:t=>[0,0,50]},sourceRectAtTime:()=>({left:-100,top:-50,width:200,height:100}),
 property:()=>({property:()=>({isTimeVarying:false,numKeys:0})}),
 toWorld:([x,y,z])=>[x,y,500+x+z],
 toComp:(pt,t)=>{
   assert.equal(pt.length,3);
   const [x,y,z]=card.toWorld(pt);
   return [600+(x-t*10)*500/z,300+y*500/z,z];
 }});
const camera={index:2,name:'Cam',matchName:'ADBE Camera Layer'};
const light={index:3,name:'Spot',matchName:'ADBE Light Layer'};
Object.assign(src,{numLayers:3,layer:i=>[card,camera,light][i-1],selectedLayers:[card]});
sampleTime=1;paths=[];
notes=render(false,false,true,true,true,1,100,10);
assert.match(notes,/레이어 1개.*제외 2개.*3D 포함 1개/);
assert.match(notes,/Cam.*카메라/);assert.match(notes,/Spot.*조명/);
near(paths[0].pts[0],[437.5,237.5]);
near(paths[0].pts[1],[600+70*500/600,300-50*500/600]);
near(paths[2].pts[0],[565,245]);
near(paths[2].pts[2],[575,255]);
near(paths[9].pts[2],[600-30*500/550,300]);
near(paths[10].pts[0],[600-20*500/550,300]);
assert.ok(paths[10].pts.every(pt=>pt.length===2));
assert.match(render(false,true,true,true,false,1,90,0,true,false,false,true,false),/3D 표시 꺼짐/);
const parent3=new AVLayer(2);parent3.threeDLayer=true;
card.parent=parent3;card.threeDLayer=false;
const project3=card.toComp;
card.toComp=(pt,t)=>{assert.equal(pt.length,2);return project3([...pt,0],t)};
paths=[];assert.match(render(false,true,false,false,false,1,100),/3D 포함 1개/);
near(paths[0].pts[0],[437.5,237.5]);
card.parent=null;card.threeDLayer=true;card.toComp=project3;
card.containingComp={};
card.property=()=>({property:()=>({dimensionsSeparated:true,isTimeVarying:false,getSeparationFollower:i=>({isTimeVarying:i===2})})});
assert.match(render(false,true,false,false,true,1,100),/경로 1개/);
const surface=new AVLayer(1);
Object.assign(surface,{name:'Screen',threeDLayer:true,startTime:1,stretch:100,
 source:{},sourceTime:t=>t-1,toComp:([x,y,z])=>[x+z/2,y,z]});
surface.source=new CompItem('3D source',1200,600,1,10,25);
surface.source.layer=()=>card;surface.source.numLayers=1;
Object.assign(src,{numLayers:1,layer:()=>surface,selectedLayers:[surface]});
for(const collapse of [false,true]){
 surface.collapseTransformation=collapse;paths=[];
 assert.match(render(false,true,false,false,false,1,100),/3D 포함 2개/);
 near(paths[0].pts[0],collapse?[100,-50]:[450,237.5]);
}
console.log('PASS 3D projection, camera movement, Z anchor, parent, separated Z and nested depth');
