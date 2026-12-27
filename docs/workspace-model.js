(function(root,factory){if(typeof module==='object'&&module.exports)module.exports=factory();else root.SetteeWorkspace=factory()})(typeof self!=='undefined'?self:this,function(){
'use strict';
const layouts={single:1,side:2,stack:2,grid:4};
function rects(w,h,p){
 const x=Math.floor(w*p.ratio/100),y=Math.floor(h*p.ratio/100),a=Math.floor(w/2),b=Math.floor(h/2);
 const r=(x,y,width,height)=>({x,y,width,height});
 switch(p.layout){case 'single':return [r(0,0,w,h)];case 'side':return [r(0,0,x,h),r(x,0,w-x,h)];case 'stack':return [r(0,0,w,y),r(0,y,w,h-y)];case 'grid':return [r(0,0,a,b),r(a,0,w-a,b),r(0,b,a,h-b),r(a,b,w-a,h-b)];default:throw Error('Invalid layout')}
}
function launchError(workspace,p,plugins){
 const counts={};if(!p.panes.some(Boolean))return 'Assign at least one source.';
 for(const id of p.panes){if(!id)continue;const s=workspace.sources.find(x=>x.id===id);if(!s)return 'Assign a source to each pane.';const plugin=plugins.find(x=>x.id===s.adapter);if(!plugin)return 'Source plugin is unavailable.';counts[s.adapter]=(counts[s.adapter]||0)+1;if(counts[s.adapter]>plugin.maxInstances)return plugin.name+' currently supports only '+plugin.maxInstances+' simultaneous pane(s).'}
 return '';
}
function defaults(plugin){return Object.fromEntries(plugin.fields.map(f=>[f.key,f.default]))}
function logoPath(plugin){return typeof plugin?.logo==='string' && /^[a-z0-9-]+\.png$/.test(plugin.logo)?'platform-logos/'+plugin.logo:null}
// Rectangular centre crop of a 16:9 view; scale tangent of the FOV
// (horizontal or vertical) to recover the original extent on the cropped axis.
function zoomFor(p,i){return p.paneFit?.[i]==='fill'?100:p.paneFit?.[i]==='zoom'?(p.zoom??0):0}
function zoomBounds(width,height,zoom){
 const fit=Math.min(width/16,height/9),cover=Math.max(width/16,height/9),scale=fit+(cover-fit)*zoom/100;
 return {width:Math.max(1,Math.round(scale*16)),height:Math.max(1,Math.round(scale*9))};
}
function fillFov(width,height,base,zoom=100){
 if(!(width>0&&height>0&&base>0&&base<180))return null;
 const aspect=width/height,source=16/9;
 const frame=zoomBounds(width,height,zoom);
 const retained=Math.min(1,width/frame.width,height/frame.height);
 return {retained,axis:aspect>=source?'vertical':'horizontal',degrees:2*Math.atan(Math.tan(base*Math.PI/360)/retained)*180/Math.PI};
}
return {layouts,rects,launchError,defaults,logoPath,fillFov,zoomFor,zoomBounds};
});
