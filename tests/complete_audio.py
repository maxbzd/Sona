"""Serve valid but incomplete responses to the real Chromium decoders."""
from playwright.sync_api import sync_playwright

with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox','--mute-audio','--disable-gpu'])
    page = browser.new_page(reduced_motion='reduce')
    page.goto('http://localhost:3000/design/')
    result = page.evaluate("""async ()=>{
      ctx=new OfflineAudioContext(2,48000,48000)
      await loadFocus()
      const get=fetch, calls=[]
      let truncateBackup=false
      window.fetch=async (url,opts)=>{
        const path=new URL(url,document.baseURI).pathname
        calls.push(path)
        const response=await get(url,opts)
        if(url.includes('/compat/')&&!truncateBackup)return response
        return new Response((await response.arrayBuffer()).slice(0,155000))
      }
      const signal=new AbortController().signal
      const tests=[deepBank[0],focusOpenings[1],extended[6][0],extended[12][0],extended[1][0]]
      for(const item of tests){
        const buffer=item.phase!=null?await readDeep(item,signal):(await readLead(item,signal)).buffer
        if(buffer.numberOfChannels!==2||buffer.duration<50)throw Error(item.file)
        if(!calls.at(-1).includes('/compat/')||needsMP3)throw Error('Wrong fallback')
        try{completeTake(item,{numberOfChannels:1,duration:200});return 'mono'}catch{}
      }
      truncateBackup=true
      for(const item of [referenceEntry,...tests]){
        try{await readLead(item,signal);return 'short '+item.file}catch{}
      }
      const t=groups[16].takes[0]
      for(const loop of [false,true]){
        try{await sample(t,loop);return 'short catalog'}catch{}
        if(cache.has(t.file+(loop?'loop':'raw')))return 'cached truncated recording'
      }
      try{await playOriginal({serial:revision,sources:[],bus:ctx.createGain()});return 'short reference'}catch{}
      if(originalBuffer)return 'cached truncated reference'
      window.fetch=async url=>new Response(await (await get(url)).arrayBuffer(),{status:206})
      try{await sample(t,false);return 'partial HTTP response'}catch{}
      window.fetch=get
      const recovered=await sample(t,false)
      if(Math.abs(recovered.duration-t.seconds)>.15)return 'retry failed'
      return 'ok'
    }""")
    assert result=='ok', result
    print('Incomplete leads, body, stereo, reference, catalog retries and per-file fallback passed')
    browser.close()
