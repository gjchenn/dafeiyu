(()=>{
  const pet=window.__pet;
  if(pet.diary){
    document.title='大肥鱼日记';
    document.body.classList.add('pet-journal-window');
    document.getElementById('pet-nav')?.remove();
    return;
  }
  const signal=type=>window.chrome.webview.postMessage(type);
  window.douyinDesktop=Object.freeze({
    getSettings:async()=>({configured:pet.ready,model:pet.model,baseUrl:'',remember:false,memoryFolder:'桌宠共享记忆'}),
    openPersonaFolder:async()=>signal('persona'),
    openMemoryFolder:async()=>signal('memory'),
    manage:()=>signal('profile')
  });
  const b=document.querySelector('#pet-model');
  b.classList.toggle('offline',!pet.ready);
  b.textContent=pet.ready?'跟随桌宠 · '+pet.model:pet.localOnly?'本地模式 · 设置 API':'连接桌宠 API';
  b.title=pet.ready?'使用桌宠已保存的接口 · 点击管理':'前往桌宠的 API 连接设置';
  b.onclick=()=>signal('profile');
  const nav=document.querySelector('#pet-nav');
  const resize=()=>{
    const w=document.documentElement.clientWidth;
    document.documentElement.style.setProperty('--pet-zoom',Math.max(.68,Math.min(1,w/958)));
  };
  window.addEventListener('resize',resize);resize();
  const observer=new MutationObserver(()=>{
    const menu=document.querySelector('.navigation nav');
    if(menu&&menu.parentElement!==nav){
       const buttons=menu.querySelectorAll('button');
       if(buttons.length===3){
         buttons.forEach((button,i)=>{button.setAttribute('data-pet-nav',String(i))});
         observer.disconnect();
       }
    }
  });
  observer.observe(document.getElementById('root'),{subtree:true,childList:true});
})();
document.addEventListener('click',event=>{if(!event.target.closest('.sidebar-label'))document.body.classList.remove('show-recent')});
