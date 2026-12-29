// Choose locally. A link with #mac or #windows always wins, including on a phone.
;(()=>{
  const root=document.documentElement
  const platform=navigator.userAgentData?.platform||navigator.platform||''
  const preferred=/^Mac|^iP(hone|ad|od)/i.test(platform)?'mac':'windows'
  const selected=()=>location.hash==='#mac'?'mac':location.hash==='#windows'?'windows':preferred
  root.dataset.os=selected()
  root.classList.add('enhanced')

  addEventListener('DOMContentLoaded',()=>{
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
    function select(view){
      const mac=root.dataset.os==='mac'
      const descriptions={
        main:['Окно Sona в режиме «Фокус»','17 режимов и 17 сценариев со своими анимациями.'],
        mini:['Мини-плеер с волнами режима «Тоны Сольфеджио»','В мини-плеере остаются анимация, таймер и управление звуком. Его можно закрепить поверх окон.'],
        quick:['Панель управления громкостью и воспроизведением',mac?
          'Нажмите значок Sona в строке меню, чтобы сменить режим или настроить громкость.':
          'Чтобы открыть меню, щёлкните правой кнопкой по значку Sona рядом с часами.'],
        widget:['Закреплённый виджет с таймером и кнопкой паузы','Закрепите виджет булавкой в меню. Тяните за название, чтобы переместить, дважды нажмите, чтобы открыть плеер.']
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
        note.textContent=description
      }
      item.onerror=()=>{
        if(ticket!==revision)return
        shot.replaceChildren()
        stage.dataset.view='missing'
        note.textContent=description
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
