const {test}=require('node:test'),assert=require('node:assert/strict'),M=require('../docs/workspace-model.js');
const catalog=['greenlight','geforcenow'].map(x=>require('../src/platforms/'+x+'.json'));
test('all pane layouts cover odd display dimensions',()=>{for(const layout of Object.keys(M.layouts)){const r=M.rects(3841,2161,{layout,ratio:40});assert.equal(r.length,M.layouts[layout]);assert.equal(r.reduce((a,p)=>a+p.width*p.height,0),3841*2161);for(const p of r)assert.ok(p.x+p.width<=3841&&p.y+p.height<=2161)}});
test('manifest supplies source defaults',()=>{assert.equal(M.defaults(catalog[0]).consoleId,'');assert.equal(M.defaults(catalog[1]).autoDetect,true)});
test('capability checks prevent duplicate or missing sources',()=>{const w={sources:[{id:'x',adapter:'greenlight'},{id:'g',adapter:'geforcenow'}]};assert.equal(M.launchError(w,{panes:['x','g']},catalog),'');assert.match(M.launchError(w,{panes:['x','x']},catalog),/simultaneous/);assert.match(M.launchError(w,{panes:['']},catalog),/Assign/)});

test('empty panes allowed when a source remains',()=>{const w={sources:[{id:'g',adapter:'geforcenow'}]};assert.equal(M.launchError(w,{panes:['','g']},catalog),'');assert.match(M.launchError(w,{panes:['','']},catalog),/Assign/)});

test('logo paths are local and plugin-owned',()=>{assert.equal(M.logoPath(catalog[0]),'platform-logos/xbox.png');assert.equal(M.logoPath(catalog[1]),'platform-logos/geforce-now.png');for(const logo of ['../x.png','https://example.com/x.png','x.svg','','a/b.png'])assert.equal(M.logoPath({logo}),null);assert.equal(M.logoPath({}),null)});
test('Fill FOV compensates for either cropped axis without stretching',()=>{
 const stacked=M.fillFov(3840,1080,90),side=M.fillFov(1920,2160,90),full=M.fillFov(1920,1080,90);
 assert.equal(stacked.axis,'vertical');assert.equal(stacked.retained,.5);assert.ok(Math.abs(stacked.degrees-126.86989765)<1e-6);
 assert.equal(side.axis,'horizontal');assert.equal(side.retained,.5);assert.ok(Math.abs(full.degrees-90)<1e-9);
 assert.equal(M.fillFov(0,1080,90),null);
});
