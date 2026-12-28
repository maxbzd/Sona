'use strict'
function longDescription(items){
 if(items===extended[12])return items.length+' фрагментов. После вступления музыка постепенно переходит в тихий фон.'
 if(items===extended[6])return items.length+' фрагментов с плавными переходами по 10 секунд.'
 if(items===extended[1])return items.length+' фрагментов с переходами в ритме музыки.'
 return (items.length===4?'4 фрагмента':items.length+' фрагментов')+' с плавными переходами по 8 секунд.'
}
function mixer(){
 openPanel(window.sonaStage?.addSettings?'Настройки':'Микшер')
 window.sonaStage?.addSettings?.(content)
 if(timed()){
  textLine('Вступление проигрывается один раз. Основной фрагмент повторяется с плавным переходом.')
  button(content,'Настроить сценарий',()=>configure(record.i,record.minutes))
  if(!finished)button(content,'Завершить сеанс',()=>{dlg.close();finishClock()})
 }else if(record){
  if(record.i===11)noisePanel()
  const longMode=record.direct&&extended[record.i]
  if(!longMode&&record.g.takes.length>1)button(content,'Смена записей <span>'+(auto?'Авто':'Повтор одной')+'</span>',()=>{auto=!auto;change();mixer()})
  textLine((longMode?longDescription(longMode)+' ':record.g.takes.length>1&&auto?'Записи режима плавно сменяют друг друга. ':'Фрагмент играет по кругу с плавным переходом. ')+'Сдвигай ползунок вправо, чтобы сделать звук светлее.')
  slider('Тембр',tone,0,()=>{if(unit?.high)filter(unit)})
  button(content,'Другие записи',()=>catalog(record.g.scenario))
 }else if(mode===0){
  textLine(focusProfile==='recording'?'Запись Endel Focus проигрывается по кругу в исходном порядке. Громкость настроена по записям Endel.':'Стрелки запускают новую последовательность фрагментов Endel Focus. Пауза сохраняет место.')
  for(const [key,label] of [['deep','Длинный сеанс'],['recording','Исходная запись Endel']]){
   button(content,label+(focusProfile===key?' <span>✓</span>':''),()=>{
    if(focusProfile===key)return
    focusProfile=key
    change();mixer()
   },focusProfile===key)
  }
  button(content,'Фокус на 25 минут <span>▶</span>',()=>{
   focusProfile='deep';bands.fill(1)
   dlg.close();resetClock(25,true);start({seed:52120651},true)
  })
  if(focusProfile==='deep'){
   content.append(document.createElement('hr'))
   ;['Низкие','Средние','Высокие'].forEach((label,i)=>slider(label,bands,i,()=>unit?.setMix?.()))
   button(content,'Восстановить баланс Focus',()=>{bands.fill(1);unit?.setMix?.();mixer()})
   button(content,'Вступление при запуске <span>'+(withIntro?'Вкл':'Выкл')+'</span>',()=>{
    withIntro=!withIntro
    try{localStorage.setItem(introKey,withIntro?'on':'off')}catch{}
    mixer()
   })
   if(withIntro)textLine('Вступление звучит целиком. Стрелки выбирают другой дубль.')
   if(unit?.deep&&!loading)button(content,savedFocus?'Заменить сохранённый сеанс':'Сохранить этот сеанс',()=>{
    if(unit.guide&&!unit.replay)unit.guide.remember(unit.current,'prefer')
    savedFocus={...(unit.guide?{profile:unit.guide.profile}:{}),version:unit.version,seed:unit.seed,opening:unit.opening,route:unit.route,skip:unit.skipIntro,bands:[...bands]}
    try{localStorage.setItem(saveKey,JSON.stringify(savedFocus))}
    catch{toast('Сохранено до закрытия страницы')}
    mixer()
    const saved=document.createElement('p');saved.textContent='Сеанс сохранён. Новый заменит его.'
    content.append(saved)
   })
   if(savedFocus&&Number.isInteger(savedFocus.seed)&&savedFocus.bands?.length===3)button(content,'Повторить сохранённый сеанс',()=>{
    focusProfile='deep';bands.splice(0,3,...savedFocus.bands)
    dlg.close();start(savedFocus,true)
   })
  }
  button(content,'Другие записи Focus',()=>takes(groups.indexOf(originals[0])))
 }else if(mode<4){
  textLine(profiles[mode]+' · '+longDescription(extended[mainIndex()]))
  slider('Тембр',tone,0,()=>{if(unit?.high)filter(unit)})
  button(content,'Выбрать запись',()=>takes(groups.indexOf(originals[mode])))
 }else{
  textLine('Основная запись Endel Nature Elements и девять дополнительных записей Endel.')
  slider('Основа',field,0,()=>{if(unit?.scene===4)ramp(unit.low.gain,field[0]*(unit.factor??1))})
  nature.forEach((v,i)=>slider(elements[i].label,nature,i,()=>{
   if(unit?.scene===4)beds(unit).catch(()=>toast('Не удалось загрузить фон'))
  }))
 }
 content.append(document.createElement('hr'))
 if(!timed()&&!nav){content.append(timerControl);tick()}
 button(content,'Анимация <span>'+(still?'Выкл':'Вкл')+'</span>',()=>{still=!still;mixer()})
}
if($('#mixer'))$('#mixer').onclick=mixer

// Studio menus. The main player ships its own drawers and timer.
function studioBrowse(scenarios){
 openPanel(scenarios?'Сценарии':'Режимы')
 dlg.classList.add('wide')
 const tabs=document.createElement('div');tabs.className='tabs switch';content.append(tabs)
 button(tabs,'Режимы · 16',()=>browse(false),!scenarios)
 button(tabs,'Сценарии · 17',()=>browse(true),scenarios)
 const sections=scenarios?[
 ['Работа и учёба',[16,17,18,26,28,25]],['Отдых и самочувствие',[19,27,30,20,21,23,24,32]],['Сон и пробуждение',[22,29,31]]
 ]:[['Работа и учёба',[0,1,2,3]],['Отдых',[6,7,8,9]],['Пространство и природа',[4,5,10,11]],['Сон',[12,13,14,15]]]
 for(const [label,indices] of sections){
  const heading=document.createElement('h3');heading.textContent=label
  const grid=document.createElement('div');grid.className='grid'
  content.append(heading,grid)
  for(const i of indices){
   const g=groups[i]
   const sub=g.name+(scenarios?' · '+lengths[i-16]+' мин':'')
   const el=button(grid,emblem(i)+'<span>'+titles[i]+'<small>'+sub+'</small></span>',()=>scenarios?configure(i):selectMode(i),i===mainIndex())
   el.dataset.index=i;el.style.setProperty('--tint',hues[i])
  }
 }
}
function studioConfigure(i,minutes=lengths[i-16]){
 let pendingMinutes
 const editing=timed()&&record.i===i&&!finished
 openPanel(titles[i])
 const info=document.createElement('div')
 info.className='intro';info.innerHTML=emblem(i)+'<span>'+groups[i].name+'</span>'
 content.append(info)
 textLine('Вступление прозвучит один раз, затем основной фрагмент будет плавно повторяться.')
 const options=document.createElement('div');options.className='durations';content.append(options)
 const input=document.createElement('input');input.type='range';input.min=1;input.max=120
 const label=document.createElement('label');label.className='duration'
 const output=document.createElement('span');label.append(output,input)
 const select=n=>{
  pendingMinutes=n;input.value=n;output.textContent=n+' мин'
  input.style.setProperty('--v',(n-1)*100/119+'%')
  for(const b of options.children)b.classList.toggle('active',Number(b.value)===n)
 }
 for(const n of [5,10,15,20,25,30,45,50,60,90])button(options,n,()=>select(n)).value=n
 input.oninput=()=>select(+input.value);select(minutes);content.append(label)
 button(content,svg('play')+(editing?'Начать заново':'Начать')+'<span></span>',()=>begin(i,pendingMinutes)).className='primary'
 if(editing)button(content,playing?'Вернуться к сеансу':'Продолжить сеанс',()=>{dlg.close();if(!playing)start()})
 button(content,'← Все сценарии',()=>browse(true))
}
function timerPanel(){
 if(timed()){
  if(finished)return configure(record.i,record.minutes||sessionLength())
  openPanel('Сценарий')
  textLine(titles[record.i]+' · '+limit+' мин')
  button(content,'Изменить длительность',()=>configure(record.i,limit))
  button(content,'Завершить сеанс',()=>{dlg.close();finishClock()})
  return
 }
 openPanel('Таймер')
 for(const n of [0,5,15,25,45,60,90,120,180,240])button(content,(n?n+' мин':'Без таймера')+(limit===n?' <span>✓</span>':''),()=>{resetClock(n);dlg.close()},limit===n)
}
function noisePanel(){
 const choices=document.createElement('div');choices.className='chips';content.append(choices)
 const colors=['#aba4ce','#fc9fc7','#fff','#a4a9b5','#70a3ff','#c6a0ff','#444456','#7bd5ad','#b57e56']
 record.g.takes.slice(0,9).forEach((t,i)=>{
  const b=button(choices,'<i style="background:'+colors[i]+'"></i>'+(i===0?'Центр':i===6?'Тёмный':t.label),()=>{
   colorIndex=i;record={...record,t};auto=false;change();mixer()
  },t===record.t)
  b.title=t.label
 })
}
timerControl.onclick=timerPanel
