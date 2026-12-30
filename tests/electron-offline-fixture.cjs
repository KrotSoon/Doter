'use strict';
// Synthetic fixture only: never load Discord's app or the user's profile.
const { app, BrowserWindow, session } = require('electron');
const fs = require('node:fs');
const path = require('node:path');
const [mode, rootArg] = process.argv.slice(-2);
const root = path.resolve(rootArg || '');
if (!['create','verify'].includes(mode) || !root.includes('r6-electron-fixture-') ||
    process.versions.electron !== '44.13.2' || process.versions.chrome !== '152.0.7977.169') {
  process.exit(2);
}
const profile = path.join(root, 'profile');
fs.mkdirSync(profile, {recursive:true});
app.setPath('userData',profile);
app.setPath('sessionData',profile);
app.commandLine.appendSwitch('disable-background-networking');
const origin = 'https://discord.com/index.html';
const original = {
  _state:{
    '2':{id:'2',enabled:true,action:'OTHER',shortcut:[[0,125,'synthetic-other']],managed:false,params:{},extra:{keep:'точно'}},
    '5':{id:'5',enabled:true,action:'PUSH_TO_TALK',shortcut:[[0,70,'synthetic-key']],managed:true,params:{},context:'synthetic-context'}
  },_version:5,unrelatedRoot:{keep:true}
};
const added={id:'6',enabled:true,action:'PUSH_TO_MUTE',shortcut:[[0,124,'0:0']],managed:false,params:{}};
const delay = ms => new Promise(resolve=>setTimeout(resolve,ms));
(async()=>{
  let win;
  try {
    await app.whenReady();
    const ses=session.defaultSession;
    // The local virtual response is the only allowed page. No Discord assets,
    // authentication or online profile ever enter this synthetic browser.
    ses.protocol.handle('https',req=>new Response('<!doctype html><meta charset=utf-8><title>Offline store fixture</title>',
      {status:req.url===origin?200:403,headers:{'content-type':'text/html'}}));
    ses.webRequest.onBeforeRequest((details,cb)=>cb({cancel:details.url!==origin}));
    win=new BrowserWindow({show:false,webPreferences:{nodeIntegration:false,contextIsolation:true,sandbox:true}});
    win.webContents.setWindowOpenHandler(()=>({action:'deny'}));
    win.webContents.on('will-navigate',(e,url)=>{if(url!==origin)e.preventDefault();});
    await win.loadURL(origin);
    const exec=js=>win.webContents.executeJavaScript(js);
    if(mode==='create'){
      await exec('localStorage.setItem("keybinds",'+JSON.stringify(JSON.stringify(original))+');true');
      for(const c of 'ABCDEF'){
        await exec('localStorage.setItem("fixture-large",'+JSON.stringify(c)+'.repeat(1048576));true');
        ses.flushStorageData();await delay(200);
      }
    }else{
      const data=await exec('({row:JSON.parse(localStorage.getItem("keybinds")),sentinel:localStorage.getItem("fixture-large") === "F".repeat(1048576)})');
      const expected={...original,_state:{...original._state,'6':added}};
      if(JSON.stringify(data.row)!==JSON.stringify(expected)||data.sentinel!==true)throw new Error('synthetic readback mismatch');
    }
    ses.flushStorageData();await delay(300);
    fs.writeFileSync(path.join(root,mode+'.json'),JSON.stringify({ok:true,electron:process.versions.electron,chromium:process.versions.chrome}));
    win.destroy();app.quit();
  }catch(e){
    fs.writeFileSync(path.join(root,mode+'.json'),JSON.stringify({ok:false,reason:String(e.message||'fixture failure')}));
    if(win&&!win.isDestroyed())win.destroy();app.exit(1);
  }
})();
