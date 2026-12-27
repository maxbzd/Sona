'use strict'
// Claim only on a user's playback request. Navigation, seeks and background
// retries must never take audio away from a more recently started tab.
function playbackOwner(onYield){
 const key='sona.playbackOwner',tab=Math.random().toString(36)
 let channel,claimId,serial=0
 try{channel=new BroadcastChannel(key)}catch{}
 function current(){
  try{return localStorage.getItem(key)}catch{return null}
 }
 function check(id=current()){
  if(!claimId||!id||id===claimId||current()===claimId)return
  claimId=null
  onYield()
 }
 if(channel)channel.onmessage=e=>check(e.data)
 addEventListener('storage',e=>{if(e.key===key)check(e.newValue)})
 return {
  check,
  claim(){
   claimId=tab+':'+(++serial)
   try{localStorage.setItem(key,claimId)}catch{}
   channel?.postMessage(claimId)
  }
 }
}
