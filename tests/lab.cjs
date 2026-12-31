const assert = require("node:assert/strict");
const {chromium} = require("playwright-core");
const {pathToFileURL} = require("node:url");
const path = require("node:path");
const fs = require("node:fs/promises");

async function run() {
  const browser = await chromium.launch({
    channel:process.env.BROWSER_CHANNEL || "chrome",
    ...(process.env.HEADED==="1" ? {headless:false} : {args:["--enable-unsafe-swiftshader"]})
  });
  try {
    const page=await browser.newPage({viewport:{width:1280,height:800}});
    const errors=[];
    page.on("pageerror",e=>errors.push(e.message));
    await page.goto(pathToFileURL(path.resolve(__dirname,"../lab/index.html")).href);
    assert.match(await page.innerText("#info"),/960 × 540/,await page.innerText("#status"));
    if(process.env.PREVIEW_PATH) await page.screenshot({path:process.env.PREVIEW_PATH});
    const png=await page.evaluate(()=>{
      const c=document.createElement("canvas");
      c.width=100; c.height=60;
      const ctx=c.getContext("2d");
      ctx.fillStyle="#806040"; ctx.fillRect(0,0,100,60);
      ctx.fillStyle="#248090"; ctx.fillRect(0,30,100,30);
      return c.toDataURL().split(",")[1];
    });
    await page.setInputFiles("#file",{name:"input.png",mimeType:"image/png",buffer:Buffer.from(png,"base64")});
    await page.waitForFunction(()=>document.querySelector("#info").textContent.startsWith("100 × 60"));
    const pixels=()=>page.evaluate(()=>{
      const gl=document.querySelector("canvas").getContext("webgl2");
      const data=new Uint8Array(4);
      draw();
      return [[10,50],[90,50],[10,10]].map(([x,y])=>{
        gl.readPixels(x,y,1,1,gl.RGBA,gl.UNSIGNED_BYTE,data);
        return Array.from(data);
      });
    });
    const [left,right]=await pixels();
    assert.notDeepEqual(left,right);
    for(const [value,expected] of [["0",right],["100",left]]){
      await page.locator("#split").fill(value);
      assert.deepEqual((await pixels()).slice(0,2),[expected,expected]);
    }
    await page.locator("#split").fill("50");
    await page.click("#neutral");
    assert.deepEqual(await pixels(),[[128,96,64,255],[128,96,64,255],[36,128,144,255]]);
    await page.click("#reset");
    await page.selectOption("#scale","2");
    async function savePng(){
      const downloading=page.waitForEvent("download");
      await page.click("#save");
      const bytes=await fs.readFile(await (await downloading).path());
      assert.deepEqual(bytes.subarray(0,8),Buffer.from("89504e470d0a1a0a","hex"));
      return bytes;
    }
    const file=await savePng();
    const exported=await page.evaluate(async b64=>{
      const img=new Image(); img.src="data:image/png;base64,"+b64; await img.decode();
      const c=document.createElement("canvas"); c.width=img.width; c.height=img.height;
      const ctx=c.getContext("2d");ctx.drawImage(img,0,0);
      return [img.width,img.height,...[10,180].map(x=>Array.from(ctx.getImageData(x,10,1,1).data))];
    },file.toString("base64"));
    assert.deepEqual(exported,[200,120,right,right]);
    // Keep near-black and near-white strokes separable, even at maximum settings.
    const extremes=await page.evaluate(()=>{
      const chart=document.createElement("canvas");
      chart.width=256; chart.height=2;
      const ctx=chart.getContext("2d");
      for(let x=0;x<256;x++){
        ctx.fillStyle="rgb("+x+","+x+","+x+")"; ctx.fillRect(x,0,1,2);
      }
      gpu.upload(chart);
      const gl=view.getContext("webgl2");
      const row=new Uint8Array(256*4);
      function render(sharp,contrast,color){
        gpu.draw({scale:1,sharp,contrast,color},0);
        gl.readPixels(0,0,256,1,gl.RGBA,gl.UNSIGNED_BYTE,row);
        return Array.from(row.filter((_,i)=>i%4===0));
      }
      return [render(0,0,0),render(100,30,50)];
    });
    assert.deepEqual(extremes[0],Array.from({length:256},(_,x)=>x));
    assert(extremes[1].slice(1,255).every(x=>x>0 && x<255));
    console.log("PASS 8-bit ramp and highlight/shadow protection");
    await page.click("#sample");
    assert.match(await page.innerText("#info"),/1920 × 1080/);
    const sample=await savePng();
    assert.deepEqual([sample.readUInt32BE(16),sample.readUInt32BE(20)],[1920,1080]);
    console.log("PASS image, split, neutral, orientation, 2x PNG, sample");
    await page.evaluate(()=>{
      window.mockSurface="cancel";
      Object.defineProperty(navigator.mediaDevices,"getDisplayMedia",{value:async opts=>{
        window.audioRequest=opts.audio;
        if(window.mockSurface==="cancel") throw Error("cancel");
        const c=document.createElement("canvas"); c.width=320; c.height=180;
        const ctx=c.getContext("2d");
        const s=c.captureStream(15);
        const track=s.getVideoTracks()[0];
        window.mockTrack=track;
        track.getSettings=()=>({displaySurface:window.mockSurface});
        const handle=setInterval(()=>{
          if(track.readyState==="ended") clearInterval(handle);
          ctx.fillRect(0,0,320,180);
        },50);
        return s;
      }});
    });
    await page.click("#capture");
    assert.match(await page.innerText("#status"),/취소/);
    for(const surface of ["monitor","browser",undefined,"window","window"]){
      await page.evaluate(s=>window.mockSurface=s,surface);
      await page.click("#capture");
      assert.equal(await page.evaluate(()=>window.audioRequest),false);
      if(surface==="window"){
        await page.waitForFunction(()=>document.querySelector("#info").textContent.includes("320 × 180"),null,{timeout:5000});
        assert(await page.isDisabled("#save"));
        if(!await page.evaluate(()=>window.stoppedOnce)){
          await page.click("#stop");
          await page.evaluate(()=>window.stoppedOnce=true);
        } else await page.evaluate(()=>window.mockTrack.dispatchEvent(new Event("ended")));
      }
      assert.equal(await page.evaluate(()=>window.mockTrack.readyState),"ended");
      assert(await page.isEnabled("#save"));
      assert.match(await page.innerText("#info"),/960 × 540/);
    }
    assert.deepEqual(errors,[]);
    console.log("PASS simulated capture, cancel, display filters, stop, ended, restore");
  } finally {await browser.close();}
}
run().catch(err=>{console.error(err);process.exitCode=1;});
