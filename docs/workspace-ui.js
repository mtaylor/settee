'use strict';
const $=id=>document.getElementById(id),M=window.SetteeWorkspace;
const desktop=!!window.chrome?.webview;
let W,plugins,themes=[],view=desktop?'home':'profiles',last='',busy=false;
const el=(tag,cls,text)=>{const e=document.createElement(tag);if(cls)e.className=cls;if(text!==undefined)e.textContent=text;return e};
const button=(label,fn,cls='')=>{const b=el('button',cls,label);b.type='button';b.onclick=()=>{if(!busy)Promise.resolve().then(fn).catch(e=>status(e.message,true))};return b};
// Local outline icons; labels remain available to assistive technology.
const iconPaths={play:['M8 5v14l11-7Z'],pencil:['M12 20h9','m16.5 3.5 4 4L9 19l-5 1 1-5Z'],trash:['M3 6h18','M8 6V3h8v3','M19 6l-1 15H6L5 6','M10 10v7','M14 10v7'],plus:['M12 5v14','M5 12h14']};
function actionIcon(name){const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');svg.setAttribute('viewBox','0 0 24 24');svg.setAttribute('aria-hidden','true');svg.setAttribute('fill',name==='play'?'currentColor':'none');svg.setAttribute('stroke','currentColor');svg.setAttribute('stroke-width','1.8');svg.setAttribute('stroke-linecap','round');svg.setAttribute('stroke-linejoin','round');svg.classList.add('action-icon');for(const d of iconPaths[name]){const path=document.createElementNS(svg.namespaceURI,'path');path.setAttribute('d',d);svg.append(path)}return svg}
function iconButton(label,icon,fn,cls='',only=false){const b=button(only?'':label,fn,cls);b.prepend(actionIcon(icon));if(only){b.setAttribute('aria-label',label);b.title=label}return b}
function platformMark(m){const mark=el('span','platform-mark');const path=M.logoPath(m);if(path){const img=el('img','platform-logo');img.src=path;img.alt=m.name;img.draggable=false;img.onerror=()=>mark.replaceChildren(el('span','platform-fallback',m.name));mark.append(img)}else if(m)mark.append(el('span','platform-fallback',m.name));return mark}
const clone=o=>JSON.parse(JSON.stringify(o)),uid=()=>crypto.randomUUID().replaceAll('-','');
let toastTimeout;
function status(msg='',error=false){
 clearTimeout(toastTimeout);
 $('status').textContent=msg;$('toast').classList.toggle('error',error);$('toast').hidden=!msg;
 if(msg&&!error)toastTimeout=setTimeout(()=>status(''),3500);
}
$('dismiss-toast').onclick=()=>status('');
async function api(route,body){let response;try{response=await fetch('api/'+route,body===undefined?{cache:'no-store'}:{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)})}catch(e){throw Error('Cannot connect to Settee. Restart the application. Your unsaved edits are still visible.')}const result=await response.json();if(!response.ok)throw Error(result.error||'Configuration request failed.');return result}
let keepalive=setInterval(()=>{if(!busy)api('ping',{}).catch(()=>{})},60000);
async function save(next){busy=true;try{W=(await api('save',next)).workspace;applyTheme();status('Saved.')}finally{busy=false}}
function applyTheme(){
 const t=themes.find(x=>x.id===W.theme)||themes[0];if(!t)return;
 for(const [key,value] of Object.entries({base:t.base,p1:t.a,p2:t.b}))document.documentElement.style.setProperty('--'+key,value);
 document.documentElement.dataset.theme=t.id;if(desktop)window.chrome.webview.postMessage({action:'theme',theme:t.id});
}
function themeSettings(root){
 const wrap=el('section','panel theme-settings');wrap.append(el('h2','','Appearance'),el('p','','Choose an arcade colour theme. Your gaming profiles stay unchanged.'));
 const cards=el('div','theme-grid');
 for(const t of themes){const select=button('',async()=>{const n=clone(W);n.theme=t.id;await save(n);render()},'theme-choice '+(W.theme===t.id?'selected':''));select.setAttribute('aria-label',t.name);select.setAttribute('aria-pressed',String(W.theme===t.id));const mini=el('span','theme-preview'),a=el('i'),b=el('i');mini.style.background=t.base;a.style.background=t.a;b.style.background=t.b;mini.append(a,b);select.append(mini,el('span','',t.name));cards.append(select)}
 wrap.append(cards);root.append(wrap)
}
function plugin(id){return plugins.find(x=>x.id===id)}
function source(id){return W.sources.find(x=>x.id===id)}
function nav(name){view=name;for(const [id,active] of [['nav-profiles',name!=='sources'],['nav-sources',name==='sources']]){const b=$(id);b.classList.toggle('active',active);if(active)b.setAttribute('aria-current','page');else b.removeAttribute('aria-current')}render()}
function heading(title,sub,action){const h=el('div','head'),t=el('div');t.append(el('h1','',title),el('p','',sub));h.append(t);if(action)h.append(action);return h}
function screen(p,preview=false){const box=el('div','screen');M.rects(3840,2160,p).forEach((r,i)=>{const s=source(p.panes[i]),pane=el('div','pane '+(s?(i%2?'seat-b':'seat-a'):'empty'));Object.assign(pane.style,{left:100*r.x/3840+'%',top:100*r.y/2160+'%',width:100*r.width/3840+'%',height:100*r.height/2160+'%'});let picture=pane;if(preview&&s&&p.paneFit?.[i]!=='native'){const z=M.zoomBounds(r.width,r.height,M.zoomFor(p,i));picture=el('div','pane-picture');pane.style.background='#090909';Object.assign(picture.style,{width:Math.min(100,100*z.width/r.width)+'%',height:Math.min(100,100*z.height/r.height)+'%',background:i%2?'var(--p2)':'var(--p1)'});pane.append(picture)}const name=el('span','pane-name',s?s.name:'Choose source');name.title=name.textContent;picture.append(name);if(s){const m=plugin(s.adapter);if(m)picture.append(platformMark(m))}box.append(pane)});return box}
function field(parent,label,type,value,change){const id=uid(),l=el('label','',label),e=el(type==='select'?'select':'input');e.id=id;l.htmlFor=id;if(type!=='select'){e.type=type;if(type==='checkbox'){e.checked=value;l.className='check';l.prepend(e);parent.append(l);e.onchange=()=>change(e.checked);return e}e.value=value;e.oninput=()=>change(type==='number'?Number(e.value):e.value)}else{e.onchange=()=>change(e.value)}parent.append(l,e);return e}
function option(select,value,label,selected){const o=el('option','',label);o.value=value;o.selected=selected;select.append(o)}
function render(){const root=$('view');root.replaceChildren();if(view==='home')home(root);else if(view==='profiles')profiles(root);else sources(root)}
async function playProfile(p){busy=true;try{const result=await api('play',{id:p.id});if(desktop){window.chrome.webview.postMessage({action:'play',plan:result.plan});status('')}else status('Starting '+p.name+'. You can return here to edit your profiles.')}finally{busy=false}}
function home(root){
 const p=W.profiles.find(x=>x.id===W.defaultProfileId)||W.profiles[0];
 if(!p){nav('profiles');return}
 const content=el('div','home-profile'),head=el('div','home-title');root.append(content);
 head.append(el('p','subtle','Default profile'),el('h1','',p.name));content.append(head,screen(p));
 const actions=el('div','actions home-actions'),play=iconButton('Play','play',()=>playProfile(p),'primary');
 const err=M.launchError(W,p,plugins);play.disabled=!!err;actions.append(play,button('Change profile',()=>nav('profiles')),button('Edit profile',()=>editProfile(p)));content.append(actions);
 if(err)content.append(el('p','warning',err));
}
function profiles(root){root.append(heading('My profiles','Choose a setup and start playing.',iconButton('New profile','plus',()=>editProfile(),'primary')));const cards=el('div','cards');root.append(cards);
 for(const p of W.profiles){
 const card=el('article','card profile-card'),info=el('div','profile-info'),detail=el('div','profile-detail'),tools=el('div','profile-tools');
 detail.append(el('h2','',p.name),el('p','',p.panes.length+' pane'+(p.panes.length===1?'':'s')+(W.defaultProfileId===p.id?' · Default':'')));
 tools.append(iconButton('Edit','pencil',()=>editProfile(p),'profile-tool',true),iconButton('Delete','trash',async()=>{if(!confirm('Delete '+p.name+'?'))return;const n=clone(W);n.profiles=n.profiles.filter(x=>x.id!==p.id);if(n.defaultProfileId===p.id)n.defaultProfileId=n.profiles[0]?.id||'';await save(n);render()},'profile-tool danger',true));info.append(detail,tools);
 const err=M.launchError(W,p,plugins),play=iconButton('Play','play',()=>playProfile(p),'primary profile-play');play.disabled=!!err;
 card.append(screen(p),info,play);if(err)card.append(el('p','warning',err));cards.append(card)}
 if(!W.profiles.length)cards.append(el('div','empty-state','Create your first profile.'))
}
function editProfile(existing, draft){const p=draft||clone(existing||{id:uid(),name:'New profile',layout:'side',ratio:50,panes:['','']});p.paneFit=Array.from({length:p.panes.length},(_,i)=>p.paneFit?.[i]||'fit');p.zoom=p.zoom??(p.paneFit.includes('fill')?100:0);const root=$('view');root.replaceChildren(heading(existing?'Edit profile':'New profile','Choose a layout, then assign your sources.',button('Back',()=>nav('profiles'),'quiet')));const wrap=el('div','editor'),left=el('div','panel'),right=el('div','panel');wrap.append(left,right);root.append(wrap);
 field(left,'Profile name','text',p.name,v=>p.name=v);left.append(el('label','','Layout'));const grid=el('div','layout-grid');left.append(grid);
 const labels={single:'Single',side:'Side by side',stack:'Stacked',grid:'Grid'};
 for(const [key,count] of Object.entries(M.layouts)){const b=button(labels[key],()=>{p.layout=key;p.panes=Array.from({length:count},(_,i)=>p.panes[i]||'');p.paneFit=Array.from({length:count},(_,i)=>p.paneFit[i]||'fit');editProfile(existing,p)},'layout-btn '+(key===p.layout?'active':''));const mini=el('span','mini '+key);for(let i=0;i<count;i++)mini.append(el('i'));b.prepend(mini);grid.append(b)}
 if(['side','stack'].includes(p.layout)){const slider=field(left,'Split ratio: '+p.ratio+'%','range',p.ratio,()=>{});slider.min=25;slider.max=75;slider.value=p.ratio;slider.oninput=()=>{p.ratio=Number(slider.value);slider.previousElementSibling.textContent='Split ratio: '+p.ratio+'%';refresh()}}
 const modeControls=[];
 const zoom=field(left,'Shared zoom: '+p.zoom+'%','range',p.zoom,()=>{});zoom.min=0;zoom.max=100;zoom.step=1;zoom.setAttribute('aria-label','Shared zoom');
 const zoomLabels=el('div','zoom-labels');zoomLabels.append(el('span','','Fit · 0%'),el('span','','Fill · 100%'));left.append(zoomLabels);
 zoom.oninput=()=>{p.zoom=Number(zoom.value);zoom.previousElementSibling.textContent='Shared zoom: '+p.zoom+'%';for(let i=0;i<p.panes.length;i++){if(p.paneFit[i]==='native')continue;p.paneFit[i]=p.zoom===0?'fit':p.zoom===100?'fill':'zoom';modeControls[i].value=p.paneFit[i]}refresh()};
 for(let i=0;i<p.panes.length;i++){
  const sel=field(left,'Pane '+(i+1),'select',p.panes[i],v=>{p.panes[i]=v;if(p.paneFit[i]==='native'&&!plugin(source(v)?.adapter)?.nativeResolutions?.length)p.paneFit[i]='fit';populateModes();refresh()});
  option(sel,'','Choose source',p.panes[i]==='');for(const s of W.sources)option(sel,s.id,s.name,p.panes[i]===s.id);
  const fit=field(left,'Pane '+(i+1)+' display mode','select',p.paneFit[i],v=>{p.paneFit[i]=v;refresh()});modeControls.push(fit);
  function populateModes(){fit.replaceChildren();option(fit,'fit','Fit',p.paneFit[i]==='fit');option(fit,'zoom','Shared zoom',p.paneFit[i]==='zoom');option(fit,'fill','Fill (crop)',p.paneFit[i]==='fill');if(plugin(source(p.panes[i])?.adapter)?.nativeResolutions?.length)option(fit,'native','Native resolution (experimental)',p.paneFit[i]==='native')}
  populateModes();
 }
 left.append(el('p','hint','Shared zoom applies to all non-native panes. Zoom crops the image without stretching; menus and HUD may be hidden. Native resolution requests an exact matching stream where the source supports it.'));
 left.append(button('+ Add source',()=>editSource(null,()=>editProfile(existing,p)),'quiet'));
 const def=field(left,'Make this my default profile','checkbox',W.defaultProfileId===p.id,()=>{});const actions=el('div','actions');actions.append(button('Save profile',async()=>{const n=clone(W);if(!p.name.trim())throw Error('Enter a profile name.');const i=n.profiles.findIndex(x=>x.id===p.id);if(i<0)n.profiles.push(p);else n.profiles[i]=p;if(def.checked||!n.defaultProfileId)n.defaultProfileId=p.id;else if(n.defaultProfileId===p.id)n.defaultProfileId=n.profiles.find(x=>x.id!==p.id)?.id||'';await save(n);nav('profiles')},'primary'),button('Cancel',()=>nav('profiles')));left.append(actions);
 let baseFov=90;
 function refresh(){right.replaceChildren(el('h2','','Preview'),screen(p,true));const err=M.launchError(W,p,plugins);if(err)right.append(el('p','warning',err+' You can still save this layout.'));const dims=M.rects(3840,2160,p);right.append(el('p','subtle','4K preview · '+dims.map((r,i)=>r.width+' × '+r.height+(p.paneFit[i]==='native'?' (Native)':M.zoomFor(p,i)>0?' ('+M.zoomFor(p,i)+'% zoom)':'')).join(' / ')));for(let i=0;i<dims.length;i++){if(p.paneFit[i]==='native'){const r=dims[i],m=plugin(source(p.panes[i])?.adapter);right.append(el('p','hint',m?.nativeResolutions?.includes(r.width+'x'+r.height)?'Pane '+(i+1)+': exact native mode available in this 4K preview, subject to client and membership.':'Pane '+(i+1)+': exact native size not listed; uncropped Fit will be used if unavailable.'))}}if(p.panes.some((_,i)=>M.zoomFor(p,i)>0)){
 const advice=el('details','fov-advice');advice.append(el('summary','','Field of view (optional)'));
 const input=field(advice,'Current in-game FOV (degrees)','number',baseFov,v=>{baseFov=v;updateFov()});input.min=30;input.max=150;input.step=1;
 const results=el('div','hint');advice.append(results);
 function updateFov(){results.replaceChildren();if(baseFov<30||baseFov>150)return;dims.forEach((r,i)=>{if(M.zoomFor(p,i)<=0)return;const f=M.fillFov(r.width,r.height,baseFov,M.zoomFor(p,i));results.append(el('p','','Pane '+(i+1)+': '+Math.round(f.degrees)+'° target · '+Math.round(f.retained*100)+'% of the '+f.axis+' view retained before adjustment.'))});results.append(el('p','','Use the same FOV convention as the game slider. This is a mathematical estimate, not a setting Settee applies; games may cap FOV.'))}
 updateFov();right.append(advice);
 }}
 refresh()
}
function windowSettings(root){
 const wrap=el('section','panel window-settings');wrap.append(el('h2','','Window management'),el('p','','Compatibility is recommended for responsive gameplay. Embedded keeps games inside Settee. Changes apply to the next gaming session.'));
 const mode=field(wrap,'Window mode','select',W.windowMode||'compatibility',async value=>{try{const n=clone(W);n.windowMode=value;await save(n);render()}catch(e){status(e.message,true);render()}});
 option(mode,'compatibility','Compatibility (recommended)',W.windowMode!=='embedded');option(mode,'embedded','Embedded (experimental)',W.windowMode==='embedded');
 root.append(wrap);
}
function sources(root){root.append(heading('Settings','Personalise Settee and manage your gaming sources.'));themeSettings(root);windowSettings(root);root.append(heading('My sources','Set up your gaming devices once and reuse them in any profile.',button('+ Add source',()=>editSource(),'primary')));const panel=el('div','panel');root.append(panel);for(const s of W.sources){const m=plugin(s.adapter),r=el('div','source-row'),ic=platformMark(m),t=el('div','grow');t.append(el('strong','',s.name),el('p','',m.name+' · '+m.client));r.append(ic,t,button('Edit',()=>editSource(s)),button('Delete',async()=>{if(W.profiles.some(p=>p.panes.includes(s.id)))throw Error('Remove this source from its profiles before deleting.');if(!confirm('Delete '+s.name+'?'))return;const n=clone(W);n.sources=n.sources.filter(x=>x.id!==s.id);await save(n);render()},'danger'));panel.append(r)}if(!W.sources.length)panel.append(el('p','','No sources yet.'))}
function editSource(existing,back=()=>nav('sources'),draft){const s=draft||clone(existing||{id:uid(),name:'',adapter:plugins[0].id,settings:M.defaults(plugins[0])});const root=$('view');root.replaceChildren(heading(existing?'Edit source':'Add source','Select a gaming platform.',button('Back',back,'quiet')));const panel=el('div','panel');panel.style.maxWidth='620px';root.append(panel);
 const typeLabel=el('label','','Platform');panel.append(typeLabel);const types=el('div','platform-picker');types.setAttribute('role','group');types.setAttribute('aria-label','Platform');
 for(const m of plugins){const choice=button('',()=>{if(s.adapter===m.id)return;s.adapter=m.id;s.settings=M.defaults(m);editSource(existing,back,s)},'platform-choice');choice.setAttribute('aria-label',m.name);choice.setAttribute('aria-pressed',String(m.id===s.adapter));choice.disabled=!!existing;choice.append(platformMark(m),el('span','',m.name));types.append(choice)}panel.append(types);
 const m=plugin(s.adapter);const name=field(panel,'Source name','text',s.name,v=>s.name=v);name.placeholder=m.name;
 const advanced=el('details');advanced.append(el('summary','','Advanced settings'));
 for(const f of m.fields){const parent=f.advanced?advanced:panel;const e=field(parent,f.label,f.type==='boolean'?'checkbox':f.type==='integer'?'number':'text',s.settings[f.key]??f.default,v=>s.settings[f.key]=v);if(f.maxLength)e.maxLength=f.maxLength;if(f.min!==undefined)e.min=f.min;if(f.max!==undefined)e.max=f.max;if(f.help)parent.append(el('p','hint',f.help))}
 if(m.fields.some(f=>f.advanced))panel.append(advanced);
 const persist=async()=>{if(!s.name.trim())s.name=m.name;const n=clone(W);const i=n.sources.findIndex(x=>x.id===s.id);if(i<0)n.sources.push(s);else n.sources[i]=s;await save(n)};
 if(m.setup){panel.append(el('p','hint',m.setup.help),button(m.setup.label,async()=>{await persist();await api('setup',{id:s.id});status('Client opened. Complete sign-in there, then return to Settee.')}))}
 const a=el('div','actions');a.append(button('Save source',async()=>{await persist();back()},'primary'),button('Cancel',back));panel.append(a)}
$('nav-profiles').onclick=()=>nav('profiles');$('nav-sources').onclick=()=>nav('sources');
window.setteeNavigate=name=>{if(W)nav(name==='sources'?'sources':name==='home'?'home':'profiles')};
window.setteeSetSession=active=>{$('session-actions').hidden=!desktop||!active};
if(desktop){
 $('resume-game').onclick=()=>window.chrome.webview.postMessage({action:'resume'});
 $('end-session').onclick=()=>window.chrome.webview.postMessage({action:'end-session'});
 $('close').hidden=true;document.body.classList.add('desktop');$('brand-home').onclick=e=>{e.preventDefault();nav('home')};}
$('close').onclick=async()=>{try{await api('close',{});clearInterval(keepalive);$('view').replaceChildren(heading('Configuration closed','You can close this browser tab.'));status('')}catch(e){status(e.message,true)}};
Promise.all([api('state'),fetch('themes.json',{cache:'no-store'}).then(r=>r.json())]).then(([data,palettes])=>{W=data.workspace;plugins=data.plugins;themes=palettes;applyTheme();render()}).catch(e=>status(e.message,true));
