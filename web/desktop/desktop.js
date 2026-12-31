// Choose locally. A link with #mac or #windows always wins, including on a phone.
;(()=>{
  const root=document.documentElement
  const platform=navigator.userAgentData?.platform||navigator.platform||''
  const preferred=/^Mac|^iP(hone|ad|od)/i.test(platform)?'mac':'windows'
  const selected=()=>location.hash==='#mac'?'mac':location.hash==='#windows'?'windows':preferred
  root.dataset.os=selected()
  root.classList.add('enhanced')

  addEventListener('DOMContentLoaded',()=>{
    // The installer preview is optional. Even its metadata stays off the
    // network until the user requests it. Keep the plain media link usable.
    const tour=document.querySelector('.tour')
    const watch=document.querySelector('.watch')
    const clip=tour.querySelector('video')
    if(location.protocol!=='file:'&&tour.showModal&&clip.canPlayType('video/mp4; codecs="avc1.640028"')){
      const play=tour.querySelector('.playClip')
      const bar=tour.querySelector('.filmBar')
      const seek=bar.querySelector('input')
      const time=bar.querySelector('.counter')
      const failure=tour.querySelector('.clipError')
      const pending=tour.querySelector('.clipLoading')
      let frame,request,source
      const useVideoFrames=!!(clip.requestVideoFrameCallback&&clip.cancelVideoFrameCallback)
      function stopFrames(){
        if(frame==null)return
        if(useVideoFrames)clip.cancelVideoFrameCallback(frame)
        else cancelAnimationFrame(frame)
        frame=null
      }
      const seconds=n=>'0:'+String(Math.floor(n)).padStart(2,'0')
      function position(){
        const t=Math.min(clip.currentTime,+seek.max)
        seek.value=t
        seek.style.setProperty('--read',100*t/seek.max+'%')
        const text=seconds(t)+' / '+seconds(+seek.max)
        if(time.textContent!==text)time.textContent=text
        const label=t.toFixed(1).replace('.',',')+' с'
        if(seek.getAttribute('aria-valuetext')!==label)seek.setAttribute('aria-valuetext',label)
      }
      function sync(){
        stopFrames()
        const state=clip.ended?'repeat':clip.paused?'play':'pause'
        play.dataset.state=state
        play.setAttribute('aria-label',{repeat:'Повторить',play:'Смотреть',pause:'Пауза'}[state])
        const tick=()=>{
          frame=null
          position()
          if(!clip.paused&&tour.open&&!document.hidden)
            frame=useVideoFrames?clip.requestVideoFrameCallback(tick):requestAnimationFrame(tick)
        }
        tick()
      }
      play.onclick=clip.onclick=()=>clip.paused?clip.play().catch(()=>{}):clip.pause()
      for(const event of ['play','pause','ended','loadedmetadata','seeked'])clip.addEventListener(event,sync)
      function failed(){
        release()
        clip.hidden=bar.hidden=pending.hidden=true
        failure.hidden=false
      }
      clip.onerror=()=>{if(tour.open&&source&&clip.error)failed()}
      function release(){
        request?.abort()
        stopFrames()
        clip.pause()
        if(source){
          clip.removeAttribute('src')
          clip.load()
          URL.revokeObjectURL(source)
          source=null
        }
      }
      // Some static hosts serve all six seconds but expose a seekable range
      // of zero. Give the decoder a local, seekable source only while open.
      async function openClip(){
        release()
        request=new AbortController()
        const {signal}=request
        if(tour.open)tour.querySelector('.closeTour').focus({preventScroll:true})
        pending.hidden=false
        clip.hidden=bar.hidden=failure.hidden=true
        if(!tour.open)tour.showModal()
        const timeout=setTimeout(()=>{if(!signal.aborted&&tour.open)failed()},20000)
        try{
          const response=await fetch(watch.href,{signal})
          if(!response.ok)throw Error()
          const movie=await response.blob()
          if(signal.aborted||!tour.open)return
          source=URL.createObjectURL(movie)
          clip.preload='auto'
          clip.src=source
          pending.hidden=true
          clip.hidden=bar.hidden=false
          sync()
          // A delayed download must not start playing in a background tab.
          if(!document.hidden)clip.play().catch(()=>{})
        }catch{
          if(!signal.aborted&&tour.open)failed()
        }finally{clearTimeout(timeout)}
      }
      tour.querySelector('.retryClip')?.addEventListener('click',openClip)
      seek.oninput=()=>{clip.currentTime=+seek.value;sync()}
      watch.setAttribute('aria-haspopup','dialog')
      watch.addEventListener('click',event=>{
        if(event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||event.button!==0)return
        event.preventDefault()
        openClip()
      })
      tour.querySelector('.closeTour').onclick=()=>tour.close()
      tour.addEventListener('click',event=>{
        if(event.target!==tour)return
        const area=tour.getBoundingClientRect()
        if(event.clientX<area.left||event.clientX>area.right||event.clientY<area.top||event.clientY>area.bottom)tour.close()
      })
      tour.addEventListener('close',()=>{
        if(!tour.open)release()
      })
      document.addEventListener('visibilitychange',()=>{if(document.hidden)clip.pause()})
      addEventListener('hashchange',()=>{if(tour.open)tour.close()})
    }

    const stage=document.querySelector('.stage')
    const shot=stage.querySelector('.shot')
    const note=document.querySelector('figcaption')
    const systems=document.querySelectorAll('[data-choice]')
    const views=document.querySelectorAll('[data-screen]')
    const art=stage.querySelector('.waves')
    // A single, static drawing behind the smaller windows. Never run an
    // animation loop while the user is downloading or reading.
    for(let strand=-7;strand<=7;strand++){
      const path=document.createElementNS(art.namespaceURI,'path')
      let d=''
      for(let x=0;x<=1000;x+=2){
        const t=x/1000, edge=Math.sin(t*Math.PI)**1.55
        const curl=66*Math.cos(13*t+strand*.32)+43*Math.sin(t*8-strand*.35)
        const y=210+(curl+strand*8)*edge
        d+=(x?'L':'M')+x+' '+y.toFixed(2)
      }
      path.setAttribute('d',d)
      path.setAttribute('opacity',(.16+Math.abs(strand)/36).toFixed(2))
      art.append(path)
    }

    let current='main',revision=0
    function show(item){
      const previous=shot.querySelector('img:last-child')
      if(previous?.getAttribute('src')===item.getAttribute('src'))return
      if(!previous||!previous.animate||matchMedia('(prefers-reduced-motion: reduce)').matches){
        shot.replaceChildren(item)
        return
      }
      // Keep the former capture visible until the next one has decoded.
      // Superseded decodes never start animations or pile up hidden images.
      previous.setAttribute('aria-hidden','true')
      shot.replaceChildren(previous,item)
      const fade=previous.animate([{opacity:getComputedStyle(previous).opacity},{opacity:0}],
        {duration:240,easing:'ease-out',fill:'forwards'})
      fade.finished.then(()=>previous.remove(),()=>previous.remove())
    }
    function describe(description){
      if(note.textContent===description)return
      note.textContent=description
      if(note.animate && !matchMedia('(prefers-reduced-motion: reduce)').matches){
        note.getAnimations().forEach(animation=>animation.cancel())
        note.animate([{opacity:.46,translate:'0 2px'},{opacity:1,translate:'0 0'}],
          {duration:240,easing:'cubic-bezier(.18,.8,.24,1)'})
      }
    }
    function select(view){
      const mac=root.dataset.os==='mac'
      const descriptions={
        main:['Окно Sona в режиме «Фокус»','17 режимов и 17 сценариев со своими анимациями.'],
        mini:['Мини-плеер с волнами режима «Тоны Сольфеджио»','В мини-плеере остаются анимация, таймер и управление звуком. Его можно закрепить поверх окон.'],
        quick:['Панель управления громкостью и воспроизведением',mac?
          'Нажмите значок Sona в строке меню, чтобы сменить режим или настроить громкость.':
          'Чтобы открыть меню, щёлкните правой кнопкой по значку Sona рядом с часами.'],
        widget:['Закреплённый виджет с таймером и кнопкой паузы','Закрепите виджет булавкой в меню. Прокрутка над динамиком меняет громкость. Двойной щелчок по названию откроет плеер.']
      }
      current=view
      const [alt,description]=descriptions[view]
      const ticket=++revision
      for(const button of views) button.setAttribute('aria-pressed',String(button.dataset.screen===view))
      const file=root.dataset.os+'-'+view+'.png'
      const item=new Image()
      item.className=view
      item.alt=alt
      item.onload=async()=>{
        if(item.decode)await item.decode().catch(()=>{})
        if(ticket!==revision)return
        show(item)
        stage.dataset.view=view
        describe(description)
      }
      item.onerror=()=>{
        if(ticket!==revision)return
        shot.replaceChildren()
        stage.dataset.view='missing'
        describe(description)
      }
      item.src=file
    }
    function update(){
      root.dataset.os=selected()
      for(const choice of systems){
        if(choice.dataset.choice===root.dataset.os)choice.setAttribute('aria-current','true')
        else choice.removeAttribute('aria-current')
      }
      select(current)
    }
    for(const button of views)button.onclick=()=>select(button.dataset.screen)
    addEventListener('hashchange',update)
    update()
  })
})()
