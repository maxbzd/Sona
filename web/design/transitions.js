// A score lends eight contours to the next one. Sample in stage space so
// local transforms (including the lake's absolute coordinates) cancel out.
function createWeave({smooth,nib,ellipse,line}){
 const count=48, knots=[4,14,24,34,44]
 const mesh=()=>Array.from({length:8},()=>new Float32Array(2*(count+1)))
 const start=mesh(),end=mesh(),pose=mesh()
 const mix=(a,b,u)=>a+(b-a)*u
 const dust=id=>id===12||id===13
 let root,buffer,source,target,elapsed,duration,base,progress=1
 let paired=false,folding=false,light=0,initialLight=0
 let direct,shower,held,initialPhases,weight=1.11,rapid,anchor
 const rows=id=>[0,1,3,11,33].includes(id)
 // Time of the last entrance stroke in each drawing, in its own local clock.
 const lengths=[.98,1.32,1.46,1.62,1.36,1.32,1.87,1.95,1.95,1.18,1.98,1.92,1.47,1.33,1.94,1.98]
 // Timed illustrations build up in layers for almost two seconds. Let
 // those layers appear before taking away the outgoing picture. Using the
 // short tone entrance here would cut off the last petals and stars.
 const extent=id=>lengths[id]??(id===33?1.3:2)
 // Pick the shortest correspondence only once, at the instant of a click.
 // Re-solving during playback would make moving curves swap neighbours.
 let pending,order,reverse
 function match(){
  const costs=[],flips=[]
  for(const a of start){
   for(const b of end){
    let forward=0,backward=0
    for(let j=0;j<=count*2;j+=12){
     const k=count*2-j
     forward+=(a[j]-b[j])**2+(a[j+1]-b[j+1])**2
     backward+=(a[j]-b[k])**2+(a[j+1]-b[k+1])**2
    }
    costs.push(Math.min(forward,backward))
    flips.push(backward<forward)
   }
  }
  // Each mask is a set of already-claimed destination contours.
  const best=new Float64Array(256).fill(Infinity),last=new Uint8Array(256)
  best[0]=0
  for(let mask=0;mask<255;mask++){
   let row=0
   for(let n=mask;n;n&=n-1)row+=8
   for(let j=0;j<8;j++){
    const next=mask|1<<j
    if(next===mask)continue
    const score=best[mask]+costs[row+j]
    if(score<best[next]){best[next]=score;last[next]=j}
   }
  }
  for(let i=7,mask=255;i>=0;i--){
   const j=last[mask]
   order[i]=j;reverse[i]=flips[i*8+j]
   mask^=1<<j
  }
 }
 function begin(from,to){
  if(still||from<0){progress=1;return}
  const resume=progress<1
  if(resume&&shower)held={sky:target===13?start:end,down:target===13,p:progress,alpha:1}
  else if(resume&&held)held.alpha*=remainingInk()
  if(!resume)held=null
  initialLight=resume?light:0
  const pair=(a,b)=>from===a&&to===b||from===b&&to===a
  source=from
  target=to
  base=weights.slice()
  initialPhases=phases.slice()
  // The last button pressed may have barely drawn a stroke. Carry the
  // clearest silhouette through a burst, dismiss the other partial layers.
  rapid=resume&&elapsed<.42
  anchor=from
  if(resume&&base[from]<.45){
   const ink=i=>base[i]*Math.min(1,initialPhases[i]/extent(i))
   for(let i=0;i<base.length;i++)if(i!==to&&ink(i)>ink(anchor))anchor=i
  }
  // Match only drawings that actually share a structure. A page and a
  // tunnel share a vanishing point, a mobile and pendulums share strings.
  paired=!resume&&pair(0,1)
  folding=!resume&&pair(1,6)
  direct=!resume&&(folding||rows(from)&&rows(to)||pair(2,3)||pair(7,15))
  shower=!resume&&dust(from)&&dust(to)
  pending=direct
  order=[0,1,2,3,4,5,6,7]
  reverse=[]
  const interval=window.sonaStage?.sequences?.focus&&pair(18,6)
  duration=rapid?.88:resume?1.18:interval?1.96:shower?1.72:direct?1.48:1.22+.22*extent(to)
  progress=elapsed=0
 }
 function advance(dt){
  if(still)progress=1
  if(progress===1)return false
  progress=Math.min(1,(elapsed+=dt)/duration)
  if(held)held.p=Math.min(1,held.p+dt/1.72)
  const p=progress
  if(!direct&&!shower){
   // Run each score's own entrance and rewind the departing drawing.
   // Retarget from the visible strokes and opacity, even on a fast reversal.
   const opening=extent(target)
   const fast=opening<1.5
   const arrive=smooth(p/(rapid?.46:fast?.63:.59))
   // Give the first ribs of the tunnel and the narrow orbit strokes
   // time to arrive before erasing the old silhouette.
   const lag=target===2?.2:target===33?.15:target===4?.085:0
   const release=rapid?smooth((p-.11)/.61):smooth((p-lag)/((fast?.79:.86)-lag))
   const clear=smooth(p/(rapid?.39:.48))
   for(let i=0;i<base.length;i++){
    if(i===target||!base[i])continue
    weights[i]=base[i]*(1-(i===anchor?release:clear))
    const end=extent(i)
    const retreat=i===6||i===2?.28:i===8?.48:.37
    const phase=Math.min(initialPhases[i],end)
    const finish=rapid&&i===anchor?Math.min(end-phase,elapsed):0
    phases[i]=(phase+finish)*(1-retreat*(rapid?release:smooth(p/.82)))
   }
   const u=rapid?p+.28*p*(1-p):fast?Math.max(0,(p-.07)/.93):p
   const time=opening*u*(1.4-.4*u)
   const previous=base[target]>.001?initialPhases[target]:0
   // Reversing a click completes the unfinished drawing without restarting it.
   const phase=time+(2-opening)*smooth((p-.88)/.12)
   phases[target]=mix(previous,2,phase/2)
   weights[target]=Math.max(.001,mix(base[target],1,arrive))
   if(p===1){phases[target]=2;weights[target]=1}
   return true
  }
  // The lattice spans the screen. Eight filaments cannot carry all
  // that light alone in the middle, particularly against the noise field.
  const grid=source===0||target===0
  // A book loses most of its ink as its two halves meet at the spine.
  const page=source===3||target===3
  const overlap=shower?.705:grid&&!paired?.655:page?.63:.58
  const out=1-smooth(p/overlap)
  const into=smooth((p-1+overlap)/overlap)
  for(let i=0;i<weights.length;i++)weights[i]=base[i]*out
  phases[target]=2
  weights[target]=Math.max(.001,weights[target]+into)
  return true
 }
 function capture(id){
  buffer=null
  if(progress===1||!direct&&!shower)return
  if(id===source)buffer=start
  if(id===target)buffer=end
 }
 function trace(first,n,curve){
  if(!buffer)return
  const m=pen.getTransform()
  const dx=m.e-root.e,dy=m.f-root.f
  for(let i=first;i<first+n;i++){
   const lane=buffer[i]
   for(let j=0;j<=count;j++){
    const [x,y]=curve(i,j/count)
    lane[j*2]=(dx+m.a*x+m.c*y)/root.a
    lane[j*2+1]=(dy+m.b*x+m.d*y)/root.d
   }
  }
 }

 // One horizontal sweep joins aligned strokes. The seam on each half of
 // the lattice and each quarter of a thread uses the same position clock.
 function join(p){
  const page=source===3||target===3
  // Two long strands lose most of their length while curling into petals.
  // Keep ink concentrated at the fold, taper it off at either end.
  const fold=folding?smooth(1-Math.abs(p-(target===6?.55:.45))/.235):0
  weight=1.11+.5*fold
  const strength=folding?.64+.34*fold:page?.74:.61
  light=strength*smooth(p/.34)*smooth((1-p)/.36)
  for(let i=0;i<8;i++){
   const a=start[i],b=end[order[i]],curve=pose[i],side=i<4?-1:1
   for(let j=0;j<=count;j++){
    const k=j*2,u=j/count,m=reverse[i]?2*count-k:k
    const v=folding?(i%4+u)/4:paired?(i%2+u)/2:u
    const q=folding?smooth((p-.077-.045*Math.abs(2*v-1))/.8):
     page?smooth((p-.17-.04*v)/.62):smooth((p-.058-.105*v)/.779)
    if(folding){
     // Relax the winding in the silk before opening the two sides
     // of the flower. The petal rows follow a single outward breath.
     const t=target===6?q:1-q,thread=target===6?a:b,flower=target===6?b:a
     const open=smooth((t-.41)/.59),bow=sin(PI*t)**2
     curve[k]=thread[k]*(1-smooth(t))+flower[k]*open
     curve[k+1]=thread[k+1]*(1-smooth(t/.78))+flower[k+1]*open+
      side*bow*(.045+.51*sin(PI*v)**2)
    }else{
     curve[k]=mix(a[k],b[m],q)
     curve[k+1]=mix(a[k+1],b[m+1],q)+side*.104*sin(PI*q)*sin(PI*v)**2
    }
   }
  }
 }
 function outlines(){
  if(light<.001)return
  for(const curve of pose){
   let length=0
   pen.beginPath()
   for(let k=0;k<curve.length;k+=2){
    pen.lineTo(curve[k],curve[k+1])
    if(k&&k%12===0)length+=Math.hypot(curve[k]-curve[k-12],curve[k+1]-curve[k-11])
   }
   stroke(light*Math.min(1,2.24/Math.max(1,length)),weight)
  }
 }
 function rain(p,down,sky,fade=1){
  const intensity=fade*smooth(p/.29)*smooth((1-p)/.34)
  const white=Math.max(.009,1.34/r)
  for(let i=0;i<8;i++)for(const j of knots){
   const k=2*j,seed=.5+.5*sin(i*35+j*19)
   const alpha=intensity*(.42+.42*seed)
   const v=(down?p:1-p)-.21*seed
   const t=Math.max(0,Math.min(1,(v-.09)/.51))
   const h=(v-.6)/.24
   const X=sky[i][k],Y=sky[i][k+1]
   const depth=.13+.65*(.5+.5*cos(i*17+j))
   const x=X+.09*t*t,y=mix(Y,depth,t*t)
   // The tail reaches the surface just after the tip. Let the first
   // ripple inherit the tip's light, then spread it over the growing rim.
   const tail=1-smooth(h/.21)
   if(tail>0){
    line(x,y,x-.008*t*tail,y-.096*t*tail,alpha*t*tail,1.12)
    nib(x,y,white*(.72+.51*seed),alpha*tail)
   }
   if(h>0&&h<1){
    const spread=smooth(h)
    const d=.016+.22*spread*(2-spread)
    ellipse(x,y,d,d*.21,alpha*(1-tail)*(1-spread)/(1+1.45*spread))
   }
  }
 }
 // Keep the last visible contours until the next drawing has taken shape.
 function remainingInk(){
  return 1-smooth(progress/.74)
 }
 function draw(){
  buffer=null
  if(progress===1)return
  if(pending){
   pending=false
   if(!paired&&!folding)match()
  }
  opacity=1
  if(direct)join(progress)
  else{
   const fade=remainingInk()
   light=initialLight*fade
   if(shower)rain(progress,target===13,target===13?start:end)
   if(held&&fade)rain(held.p,held.down,held.sky,held.alpha*fade)
   else held=null
  }
  outlines()
 }
 return {begin,advance,capture,trace,draw,get active(){return progress<1},
  get paired(){return paired},get folding(){return folding},get taking(){return !!buffer},
  origin(){root=pen.getTransform()}}
}
