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
