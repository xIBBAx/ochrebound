// Usage: node tools/qa/web_type_check.cjs <packaged directory> <evidence directory> [--before] [--quick]
// The title, menu model, tabs, warning, rebind dialog and phone gate run as shipped.
// For waits, unavailable hardware and film states we exercise the actual DOM in isolation.
const { chromium } = require('playwright-core');
const fs = require('node:fs'), path = require('node:path'), http = require('node:http');
const root = path.resolve(process.argv[2]), out = path.resolve(process.argv[3]);
const before = process.argv.includes('--before'), quick = process.argv.includes('--quick');
const sizes = [[1280,720],[1920,1080],[2560,1440],[1440,1080],[2560,1080]];
const mime = {'.html':'text/html','.js':'text/javascript','.mjs':'text/javascript','.css':'text/css','.svg':'image/svg+xml',
  '.woff2':'font/woff2','.webp':'image/webp','.wasm':'application/wasm','.mp4':'video/mp4','.ogg':'audio/ogg','.json':'application/json'};
const server = http.createServer((req,res) => {
  const name = decodeURIComponent(req.url.split('?')[0]).slice(1) || 'index.html';
  const file = path.resolve(root,name);
  if (!file.startsWith(root+path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) return res.writeHead(404).end();
  res.setHeader('Content-Type',mime[path.extname(file)] || 'application/octet-stream');
  res.setHeader('Content-Length',fs.statSync(file).size);
  fs.createReadStream(file).pipe(res);
});
const results = [], errors = [];
function measure() {
  const nodes = document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);
  let n;
  const runs = [], sizes = new Set(), errors = [];
  while ((n=nodes.nextNode())) {
    const el = n.parentElement;
    if (!n.data.trim() || el.closest('script,style,noscript,.vh')) continue;
    const style = getComputedStyle(el);
    if (style.visibility !== 'visible') continue;
    let alpha = 1;
    for (let p=el; p; p=p.parentElement) alpha *= +getComputedStyle(p).opacity;
    if (alpha <= .02) continue;
    if (style.color.startsWith('rgba') && parseFloat(style.color.split(',')[3]) <= .02) continue;
    const range = document.createRange();
    range.selectNodeContents(n);
    for (const b of range.getClientRects()) {
      if (!b.width || !b.height) continue;
      const text=n.data.trim().slice(0,64), size=parseFloat(style.fontSize);
      sizes.add(size);
      if (size < 16) errors.push(text+' below 16px');
      if (style.fontFamily.replace(/["']/g,'') !== 'Cormorant Garamond' ||
        !document.fonts.check(style.fontStyle+' '+style.fontWeight+' '+size+'px "Cormorant Garamond"',text)) errors.push(text+' font '+style.fontFamily);
      if (!['400','700'].includes(style.fontWeight)) errors.push(text+' weight '+style.fontWeight);
      if (b.left < 0 || b.top < 0 || b.right > innerWidth || b.bottom > innerHeight) errors.push(text+' outside viewport');
      if (/[—–]/.test(text)) errors.push(text+' long dash');
      for (const a of runs) if (a.left<b.right && a.right>b.left && a.top<b.bottom && a.bottom>b.top) errors.push(a.text+' crosses '+text);
      runs.push({text, ...b.toJSON(),size});
    }
  }
  if (sizes.size>4) errors.push('sizes '+[...sizes].join(','));
  if (!runs.length) errors.push('no visible type');
  return {sizes:[...sizes],runs,errors};
}
async function verifyPrints(page, group, expected) {
  return page.evaluate(async ({group, expected})=>{
    const items=[...document.querySelectorAll(group)];
    if (items.map(n=>n.dataset.print).join(' ')!==expected) return false;
    const marks=items.map(n=>getComputedStyle(n,'::before'));
    const cells=new Set(marks.map(m=>m.maskImage+' '+m.maskPosition));
    if (cells.size!==items.length || marks.some(m=>parseFloat(m.width)<16 || !m.maskImage.includes('.svg'))) return false;
    const images=new Set(marks.map(m=>m.maskImage.match(/url\(["']?([^"')]+)/)[1]));
    for (const url of images) {
      const img=new Image();
      img.src=url;
      await img.decode();
      if (img.naturalWidth!==256 || img.naturalHeight!==(url.includes('presslinks')?128:192)) return false;
    }
    return true;
  },{group,expected});
}

async function check(browser,url,w,h,zoom,calm,mobile=false) {
  const tag=w+'x'+h, dir=path.join(out,tag), id=tag+' @'+zoom+(calm?' calm':'');
  const capture=zoom===1 && (!calm || mobile) && (w<=1920 || quick);
  if (capture) fs.mkdirSync(dir,{recursive:true});
  const page=await browser.newPage({viewport:{width:Math.round(w/zoom),height:Math.round(h/zoom)},
    deviceScaleFactor:zoom,reducedMotion:calm?'reduce':'no-preference',isMobile:mobile,hasTouch:mobile});
  page.setDefaultTimeout(7000);
  page.on('pageerror',e=>errors.push(id+' '+e.message));
  await page.addInitScript(() => {
    window.pad = {connected:true,axes:[0,0],buttons:Array.from({length:16},()=>({pressed:false}))};
    Object.defineProperty(navigator,'getGamepads',{value:()=>[window.pad]});
  });
  const key=k=>page.keyboard.press(k);
  const pad=async k=>page.evaluate(async k=>{
    const frame=()=>new Promise(requestAnimationFrame);
    window.pad.buttons[k].pressed=true; await frame();await frame();
    window.pad.buttons[k].pressed=false; await frame();await frame();
  },k);
  const expect=(v,desc)=>{if(!v)errors.push(id+' '+desc);};
  const snap=async name=>{
    await page.evaluate(async()=>{await document.fonts.ready;await new Promise(requestAnimationFrame);});
    const result=await page.evaluate(measure);
    results.push({id,name,...result});
    for (const msg of result.errors) errors.push(id+' '+name+' '+msg);
    if (capture) await page.screenshot({path:path.join(dir,name+'.jpg'),quality:94});
  };
  const checkLinks=async selector=>{
    const links=page.locator(selector+' a');
    const names=['Trailer','About','GitHub','Field Guide'];
    expect(await verifyPrints(page,selector+' a','trailer about github guide'), 'four link marks');
    const positions=()=>links.evaluateAll(nodes=>nodes.map(a=>{
      const {x,y,width,height}=a.getBoundingClientRect();
      return [x,y,width,height];
    }));
    const captions=()=>links.evaluateAll(nodes=>nodes.filter(a=>
      +getComputedStyle(a.querySelector('span')).opacity>0).map(a=>a.innerText.trim()));
    const rest=await positions();
    expect(rest.every(([, ,w,h])=>w>=44 && h>=44),'small footer target');
    expect(!(await captions()).length,'footer names visible at rest');
    if(mobile) return;
    for(let i=0;i<names.length;i++){
      await links.nth(i).hover();
      expect((await captions()).join()===names[i],'hover '+names[i]);
      expect(JSON.stringify(await positions())===JSON.stringify(rest),'moving footer');
      await snap('link-'+['trailer','about','github','guide'][i]);
    }
    await page.mouse.move(1,1);
    expect(!(await captions()).length,'footer names after pointer left');
    await page.focus('#opts');
    for(const name of names){
      await key('Tab');
      expect((await captions()).join()===name,'keyboard '+name);
    }
    await page.focus('#wander');
    expect(!(await captions()).length,'footer names after focus left');
  };
  try {
    await page.goto(url,{waitUntil:'domcontentloaded'});
    await page.evaluate(()=>document.fonts.ready);
    if(mobile) {
      await page.waitForSelector('#mobile-gate');
      await page.evaluate(()=>document.getElementById('mx-plate').decode());
      if (!before) {
        expect(await verifyPrints(page,'.mx-actions > *','trailer link'), 'phone actions');
        expect(await verifyPrints(page,'.mx-places > a','listen display'), 'phone places');
        expect(await verifyPrints(page,'.mx-links a','about guide github'), 'phone resources');
        expect(await page.$$eval('.mx-links a',n=>n.every(a=>a.getAttribute('aria-label')&&!a.textContent.trim())),'phone resources are named marks');
        const small=await page.$$eval('#mobile-gate :is(a,button):not([hidden])',n=>n.filter(e=>e.offsetParent).map(e=>e.getBoundingClientRect()).filter(r=>r.height<44).length);
        expect(!small,'phone targets under 44 px');
      }
      await snap('mobile');
      await page.click('#mx-copy'); await snap('copied'); return;
    }
    await page.waitForFunction(()=>window.__titleReady || document.querySelector('#ink.in'));
    await page.waitForTimeout(capture?950:350);
    if (calm) await page.evaluate(()=>window.dispatchEvent(new Event('gamepadconnected')));
    await snap('title');
    expect(!(await page.textContent('#note')).trim(),'default note');
    const locked = async () => page.evaluate(() => {
      const chapter = document.querySelector('#chapter');
      const wander = document.querySelector('#wander');
      if (!chapter || !chapter.disabled || !chapter.offsetHeight ||
          chapter.textContent.trim() !== 'Chapter 1' || chapter.getAttribute('aria-label') !== 'Chapter 1, locked') return false;
      chapter.focus();
      chapter.click();
      return !document.querySelector('#title').hidden && chapter !== document.activeElement &&
        wander.matches('#menu button:first-child:enabled.on') && !chapter.classList.contains('on');
    });
    if (!before) {
      expect(await locked(), 'chapter open on first visit');
      await checkLinks('#foot-l');
      expect(await verifyPrints(page,'#leaves button','gauge display pad'), 'options marks');
      expect(await verifyPrints(page,'#acts button','check return edit'), 'save marks');
      expect(await page.evaluate(async()=>{
        const buttons=[...document.querySelectorAll('#menu button')];
        const marks=buttons.map(b=>getComputedStyle(b,'::before'));
        if (marks.length!==4 || new Set(marks.map(m=>m.maskPosition)).size!==4 ||
            marks.some(m=>parseFloat(m.width)<20 || !m.maskImage.includes('presshouse.svg'))) return false;
        const sheet=new Image();
        sheet.src=marks[0].maskImage.match(/url\(["']?([^"')]+)/)[1];
        await sheet.decode();
        return sheet.naturalWidth===256 && sheet.naturalHeight===192;
      }), 'missing or duplicated title mark');
      await page.focus('#wander'); await key('Tab');
      expect(await page.evaluate(()=>document.activeElement.id==='sound'), 'tab stops on chapter');
      await key('Shift+Tab');
      expect(await page.evaluate(()=>document.activeElement.id==='wander'), 'reverse tab stops on chapter');
      await snap('locked');
    }
    const options = before ? ['play','wander','sound','opts'] : ['wander','sound','opts'];
    for (const item of options) {
      if (item===options[0]) await page.focus('#'+item);
      else if (calm) await pad(13); else await key('ArrowDown');
      expect(await page.locator('#'+item+'.on').count() && (await page.textContent('#note')).trim(),'focus '+item);
      await snap(item);
    }
    if (calm) await pad(0); else await key('Enter');
    await page.waitForSelector('#ledger:not(.gone)');
    let box;
    for (let tab=0;tab<3;tab++) {
      if (tab) { if(calm) await pad(5);else await key('e'); }
      await page.waitForTimeout(before?690:275);
      await snap('options-'+tab);
      expect(await page.locator('#leaves .on[data-leaf="'+tab+'"]').count(),'leaf '+tab);
      const geom=await page.evaluate(()=>{
        const r=s=>document.querySelector(s).getBoundingClientRect();
        return {sheet:[r('.sheet').height,r('#ledger-h').top,r('#foot').top],values:[...document.querySelectorAll('.vt')].map(e=>e.getBoundingClientRect().right),
          machine:document.querySelector('#machine').textContent,scroll:document.querySelector('.sheet-scroll').scrollHeight-r('.sheet-scroll').height};
      });
      if (box) expect(geom.sheet.every((x,i)=>Math.abs(x-box[i])<1),'moving leaf');
      box=geom.sheet;
      expect(Math.max(...geom.values)-Math.min(...geom.values)<1,'uneven values');
      expect(geom.scroll<1,'sheet overflow');
      expect(!/ANGLE|D3D|threads|0x|Vulkan|OpenGL|vs_/.test(geom.machine),'raw driver');
      if (!before) {
        // Stress the actual CSS zoom used by the game's largest UI preference.
        await page.evaluate(()=>document.documentElement.style.setProperty('--ui','1.3'));
        await snap('large-'+tab);
        expect(await page.locator('.sheet-scroll').evaluate(el=>el.scrollHeight<=el.clientHeight+1),'large sheet overflow '+tab);
        await page.evaluate(()=>document.documentElement.style.setProperty('--ui','1'));
      }
      if(tab===0) { if(calm)await pad(14); else await key('ArrowLeft'); }
    }
    const button=(k,b)=>calm?pad(b):key(k);
    if(before) await page.click('#rows .row:first-child .l');
    else {
      await button('ArrowDown',13); await button('Enter',0);
      expect(await page.isVisible('#rows .listening'),'listening row');
    }
    await snap('rebind'); await button('Escape',1);
    if(calm) await pad(1);else await key('Escape');
    expect(await page.isVisible('[data-act="2"]'),'missing save warning');
    await snap('unsaved');
    if (await page.isVisible('[data-act="2"]')) {
      await button('Escape',1); // keep editing
      await button('Escape',1); await button('ArrowRight',15); await button('Enter',0); // discard
      await page.waitForTimeout(450);
      expect(await page.evaluate(()=>document.activeElement.id==='opts'),'focus return');
    }
    if (!before) {
      // Use a fresh browser context per case. No preferences leave this test.
      await button('Enter',0); await page.waitForSelector('#ledger:not(.gone)');
      await button('ArrowLeft',14); await button('Escape',1);
      await button('Enter',0); await page.waitForTimeout(450);
      expect(await page.isHidden('#ledger'),'explicit save');
      expect(await page.textContent('#now')==='Saving…','premature save confirmation');
      // Graphics need two steady seconds. Verify the UI and the stored choice,
      // then reopen the sheet from a new document to exercise the GPU check.
      await page.waitForFunction(()=>document.querySelector('#now').textContent==='Saved' &&
        JSON.parse(localStorage.getItem('ochre.options')||'{}').quality===3,null,{timeout:15000});
      await page.evaluate(()=>{
        localStorage.setItem('ochre.ch1','1');
        localStorage.setItem('ochre.story.notes','4');
      });
      await page.reload({waitUntil:'domcontentloaded'});
      await page.waitForFunction(()=>window.__titleReady || document.querySelector('#ink.in'));
      await page.waitForTimeout(capture?940:400);
      expect(await locked(),'returning player offered chapter');
      expect(await page.evaluate(()=>localStorage.getItem('ochre.ch1')==='1' &&
        localStorage.getItem('ochre.story.notes')==='4'),'chapter progress changed');
      await page.focus('#wander'); await snap('returning');
      await page.evaluate(()=>document.documentElement.style.setProperty('--ui','1.3'));
      await snap('large-title');
      await page.evaluate(()=>document.documentElement.style.setProperty('--ui','1'));
      await page.click('#opts'); await page.waitForSelector('#ledger:not(.gone)');
      await page.waitForTimeout(350);
      expect(await page.textContent('#rows .row:first-child .vt')==='Painterly High','preset after reload');
      expect(await page.textContent('#now')==='Saved','saved state after reload');
      await snap('saved');
      await key('Escape'); await page.waitForTimeout(480);
    }
    // Force the same public display states a failed context, download or video would set.
    await page.evaluate(()=>{
      for(const id of ['title','ledger','welcome','lost','presenting','filmbar','gold','pause','teach']) document.getElementById(id).hidden=true;
    });
    for(const [name,element,copy] of [
      ['loader','gold'],['presenting','presenting'],['film','filmbar'],['ready','filmbar'],
      ['walk','teach','A / D · walk'],['jump','teach','Space · jump'],['read','teach','E · look and read'],
      ['stitch','teach','Q · stitch     H · change the hour'],['folio','teach','Drag to seek · F for full size · Esc to return'],
      ['pause','pause'],['unavailable','welcome'],['old-browser','welcome'],['small','welcome'],['lost','lost']]) {
      await page.evaluate(([name,id,copy])=>{
        const el=document.getElementById(id);
        el.hidden=false;el.style.opacity=1;el.style.transition='none';
        if(id==='gold') {
          el.classList.add('shown','wait');document.querySelector('#gpct').textContent='74 %';
          document.querySelector('#bar').style.transform='scaleX(.74)';
          el.getAnimations({subtree:true}).forEach(anim=>{anim.pause();anim.currentTime=1000;});
        }
        if(id==='pause') document.querySelector('#pline').textContent='Returning to the street…';
        if(id==='teach') {
          el.classList.toggle('top',name==='folio');
          const template=document.getElementById('teach-'+name);
          if(template) el.replaceChildren(template.content.cloneNode(true));
          else el.textContent=copy;
          el.classList.add('on');
        }
        if(name==='ready'){ document.querySelector('#fstate').textContent='Ready';document.querySelector('#skip').textContent='Enter the street →'; }
        if(id==='welcome') {
          const small=name==='small';
          for(const key of ['reload','listen','trailer','guide','copy']) document.getElementById('w-'+key).hidden=small;
          for(const key of ['fs','enter']) document.getElementById('w-'+key).hidden=!small;
          if (small || name==='old-browser') {
            document.querySelector('#w-title').textContent=small?'WIDEN THIS WINDOW':'UPDATE YOUR BROWSER';
            document.querySelector('#w-say').textContent=small?
              'The Old Quarter is composed for a wider desktop window. Expand this window or switch to full screen for a clear view of the street.':
              'This browser is missing WebAssembly 2023 or native gzip stream support required by Ochrebound. Open this link in a current desktop version of Chrome, Edge, Firefox, or Safari.';
          }
        }
      },[name,element,copy]);
      await snap(name);
      if(!before && element==='teach' && name!=='folio') {
        expect(await page.locator('#teach kbd').count()===(['walk','stitch'].includes(name)?2:1), name+' keys');
      }
      await page.evaluate(id=>document.getElementById(id).hidden=true,element);
    }
    await page.goto(url+'404.html');await snap('404');
  } catch(e){errors.push(id+' '+e.message.slice(0,230));}
  finally {await page.close();}
}
(async()=>{
  fs.mkdirSync(out,{recursive:true});
  await new Promise(r=>server.listen(0,'127.0.0.1',r));
  const url='http://127.0.0.1:'+server.address().port+'/';
  const browser=await chromium.launch({channel:process.env.QA_BROWSER||'chrome',headless:true,
    args:['--enable-unsafe-swiftshader','--autoplay-policy=user-gesture-required']});
  try {
    for (const [w,h] of (before||quick?sizes.slice(0,2):sizes)) {
      for(const zoom of (before||quick?[1]:[1,1.25])) for(const calm of (before||quick?[false]:[false,true])) {
        await check(browser,url,w,h,zoom,calm);
        console.log(w,h,zoom,calm,results.length,'states',errors.length,'errors');
        if (!results.length && errors.length>1) throw new Error(errors[0]);
      }
    }
    for(const [w,h] of [[390,844],[360,640],[844,390]]) await check(browser,url,w,h,1,true,true);
  } finally {
    await browser.close();server.close();
    fs.writeFileSync(path.join(out,'web-report.json'),JSON.stringify({errors,results},null,1));
    console.log(results.length+' states, '+errors.length+' errors',errors.slice(0,12));
    if(errors.length && !before) process.exitCode=1;
  }
})().catch(e=>{console.error(e);server.close();process.exitCode=1;});
