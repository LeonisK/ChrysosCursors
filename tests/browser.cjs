const {chromium}=require('playwright'),path=require('path'),{pathToFileURL}=require('url'),assert=require('node:assert/strict');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true,args:['--disable-background-networking','--no-first-run']});
 try{
  const page=await browser.newPage({viewport:{width:1250,height:940}});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(path.resolve('release/悬停试用.html')).href);
  const count=await page.evaluate(async()=>{
   let ids=new Set();
   for(const b of tabs){
    b.click();
    await Promise.all(cells.map(c=>c.querySelector('img').decode()));
    for(const c of cells){
     c.dispatchEvent(new Event('pointerenter'));
     if(!c.style.cursor.includes('data:image/png')||!document.querySelector('output').textContent.includes(asset(+c.dataset.role).title))throw new Error('cursor');
     ids.add(c.style.cursor);
    }
   }
   return ids.size;
  });
  assert.equal(count,208);
  await page.locator('a').click();await page.keyboard.type('hello');assert.equal(await page.locator('input').inputValue(),'hello');
  await page.locator('#drag').hover();await page.mouse.down();await page.mouse.move(880,650);await page.mouse.up();
  assert(await page.locator('#drag img').evaluate(i=>!!i.style.left));
  await page.click('#sys');await page.waitForFunction(()=>getComputedStyle(document.querySelector('input')).cursor==='text');
  await page.click('#sys');
  for(const b of await page.locator('.sizes button').all())await b.click();
  await page.locator('.cell').first().hover();
  await page.screenshot({path:'build/browser.png',fullPage:true});
  for(const width of [375,768,1240]){
   await page.setViewportSize({width,height:890});
   assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  }
  assert.deepEqual(errors,[]);console.log('OK: 208 cursors, 14 schemes, keyboard, drag, sizes, mobile, system mode.');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
