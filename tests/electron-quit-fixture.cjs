'use strict';
// Exact same-engine synthetic fixture. No Discord app/account/profile or global
// keyboard input. Invoke the menu item itself to exercise its app.quit callback.
const { app, BrowserWindow, Menu, session } = require('electron');
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(process.argv.at(-1) || '');
if (!root.includes('r7-electron-quit-fixture-') ||
    process.versions.electron !== '44.13.2' || process.versions.chrome !== '152.0.7977.169') process.exit(2);
fs.mkdirSync(root, {recursive:true});
app.setPath('userData',path.join(root,'profile'));
app.setPath('sessionData',path.join(root,'profile'));
app.commandLine.appendSwitch('disable-background-networking');
let win, quitting = false, closeHidden = false, menuInvoked = false, ordinaryCloseCount = 0;
const report = p => fs.writeFileSync(path.join(root,'quit.json'),JSON.stringify(p));
app.on('before-quit',()=>{quitting=true;});
app.on('will-quit',()=>{
  report({ok:quitting&&closeHidden&&menuInvoked&&ordinaryCloseCount===1,electron:process.versions.electron,chromium:process.versions.chrome,closeHidden,menuInvoked,ordinaryCloseCount});
});
(async()=>{
  try{
    await app.whenReady();
    const ses=session.defaultSession;
    ses.webRequest.onBeforeRequest((d,cb)=>cb({cancel:!d.url.startsWith('data:text/html,')}));
    win=new BrowserWindow({show:false,webPreferences:{nodeIntegration:false,contextIsolation:true,sandbox:true}});
    win.on('close',e=>{
      if(!quitting){ordinaryCloseCount++;e.preventDefault();win.hide();}
    });
    const menu=Menu.buildFromTemplate([{label:'File',submenu:[
      {label:'Exit',id:'exit-fixture',accelerator:'Alt+F4',click:()=>{menuInvoked=true;app.quit();}}
    ]}]);
    Menu.setApplicationMenu(menu);win.setMenuBarVisibility(false);
    await win.loadURL('data:text/html,<title>isolated fixture</title>');
    win.close(); // normal WM_CLOSE equivalent: remains alive.
    closeHidden=ordinaryCloseCount===1&&!win.isDestroyed()&&!win.isVisible()&&!quitting;
    if(!closeHidden)throw new Error('ordinary close did not retain app');
    const exit=menu.getMenuItemById('exit-fixture');
    if(!exit||exit.accelerator!=='Alt+F4')throw new Error('menu accelerator mismatch');
    exit.click(exit,win,{}); // call same handler as the menu accelerator; no key injection.
  }catch(e){report({ok:false,reason:String(e.message||'fixture failure')});app.exit(1);}
})();
