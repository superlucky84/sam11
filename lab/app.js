"use strict";
const el = id => document.getElementById(id);
const message = text => { el("status").textContent = text; };
const view = el("view");
const controls = ["sharp","contrast","color"];
const video = document.createElement("video");
video.muted = true;
video.playsInline = true;
let gpu, stream, callback, still, revision=0;

function chart() {
  const source=document.createElement("canvas");
  source.width=960; source.height=540;
  const ctx=source.getContext("2d");
  const sky=ctx.createLinearGradient(0,0,0,540);
  sky.addColorStop(0,"#efcca1"); sky.addColorStop(0.56,"#97b5af"); sky.addColorStop(1,"#304f54");
  ctx.fillStyle=sky; ctx.fillRect(0,0,960,540);
  ctx.fillStyle="#ffedbf"; ctx.beginPath(); ctx.arc(715,138,68,0,7); ctx.fill();
  for(let i=0;i<6;i++){
    ctx.fillStyle=["#b2aaa0","#859c97","#628887","#466f74","#31565b","#193942"][i];
    ctx.beginPath(); ctx.moveTo(0,540);
    for(let x=0;x<=960;x++){
      const t=x/79+i*5;
      ctx.lineTo(x,175+i*49+36*Math.sin(t)+17*Math.cos(2.7*t)+5*Math.sin(11*t)+2*Math.cos(47*t));
    }
    ctx.lineTo(960,540); ctx.fill();
  }
  ctx.fillStyle="#263e43"; ctx.font="bold 32px serif"; ctx.fillText("능선과 안개",40,60);
  ctx.font="16px sans-serif"; ctx.fillText("가는 획과 색의 경계를 비교하세요",42,92);
  ctx.fillStyle="#10272d"; ctx.fillRect(0,424,960,116);
  for(const x of [36,516]){
    ctx.fillStyle="#f2e4ca"; ctx.font="20px serif"; ctx.fillText("바람이 산을 넘고 물길을 따라",x,465,273);
    for(let i=0;i<12;i++){
      ctx.fillStyle="hsl("+(i*30)+" 46% 58%)"; ctx.fillRect(x+i*23,487,22,21);
    }
    for(let i=0;i<55;i++){
      ctx.fillStyle=i%2?"#e9daba":"#536567"; ctx.fillRect(x+295+i*2,452,1,56);
    }
  }
  return source;
}
function draw(boundary=el("split").value/100) {
  const settings={scale:Number(el("scale").value)};
  for(const id of controls){
    settings[id]=Number(el(id).value);
    el(id+"Val").value=settings[id];
  }
  el("info").textContent=gpu.draw(settings,boundary);
}
function release() {
  if(callback!=null) video.cancelVideoFrameCallback(callback);
  callback=null;
  const old=stream;
  stream=null;
  if(old) old.getTracks().forEach(track=>track.stop());
  video.srcObject=null;
  el("stop").hidden=true;
  el("capture").hidden=false;
  el("save").disabled=false;
}
function stop(text="공유를 중지했습니다.") {
  revision++;
  release();
  gpu.upload(still); draw(); message(text);
}
function setStill(image,text) {
  gpu.upload(image);
  release();
  still=image;
  draw(); message(text);
}
async function loadFile(file) {
  if(!file) return;
  const job=++revision;
  const url=URL.createObjectURL(file);
  try {
    if(!["image/jpeg","image/png","image/webp"].includes(file.type)) throw Error();
    const img=new Image();
    img.src=url;
    await img.decode();
    if(job===revision) setStill(img,"로컬 이미지 · 보정본만 저장됩니다.");
  } catch {
    if(job===revision) message("이미지 형식이나 크기를 확인하세요. PNG, JPEG, WebP를 지원합니다.");
  } finally { URL.revokeObjectURL(url); }
}
async function capture() {
  if(!navigator.mediaDevices?.getDisplayMedia || !video.requestVideoFrameCallback)
    return message("이 환경에서는 창 공유를 지원하지 않습니다. 최신 Chrome 또는 Edge에서 열어 주세요.");
  const job=++revision;
  el("capture").disabled=true;
  let selected;
  try {
    selected=await navigator.mediaDevices.getDisplayMedia({video:{displaySurface:"window"},audio:false});
    if(job!==revision) return;
    const track=selected.getVideoTracks()[0];
    if(track?.getSettings().displaySurface!=="window") {
      message("창 하나만 허용합니다. 창 유형을 확인할 수 없어 공유를 종료했습니다.");
      return;
    }
    stream=selected;
    track.onended=()=>{ if(stream===selected) stop(); };
    el("capture").hidden=true;
    el("stop").hidden=false;
    el("save").disabled=true;
    video.srcObject=selected;
    await video.play();
    if(stream!==selected) return;
    message("창 공유 중 · 게임 창에서 조작하세요.");
    function update(){
      if(stream!==selected) return;
      try{
        gpu.upload(video); draw();
        callback=video.requestVideoFrameCallback(update);
      }catch(err){stop(err.message);}
    }
    update();
  } catch {
    if(stream===selected && selected) stop("공유 화면을 재생할 수 없습니다.");
    else if(job===revision) message("공유가 취소되었거나 권한이 없습니다.");
  } finally {
    if(selected && stream!==selected) selected.getTracks().forEach(track=>track.stop());
    el("capture").disabled=false;
  }
}
function save() {
  if(stream) return;
  draw(0);
  view.toBlob(blob=>{
    if(!blob) return message("PNG 저장 실패 · 배율을 낮춰 보세요.");
    const link=document.createElement("a");
    link.href=URL.createObjectURL(blob); link.download="sam11-preview.png";
    link.click(); setTimeout(()=>URL.revokeObjectURL(link.href),30000);
  });
  draw();
}
try{
  gpu=renderer(view);
  el("sample").onclick=()=>{revision++; setStill(chart(),"합성 시험 화면 · 아래 슬라이더로 원본과 보정을 비교하세요.");};
  el("open").onclick=()=>el("file").click();
  el("file").onchange=()=>{loadFile(el("file").files[0]);el("file").value="";};
  el("capture").onclick=capture;
  el("stop").onclick=()=>stop();
  el("save").onclick=save;
  for(const id of [...controls,"scale","split"]) el(id).oninput=()=>draw();
  for(const mode of ["neutral","reset"]) el(mode).onclick=()=>{
    for(const id of controls) el(id).value=mode==="neutral"?0:el(id).defaultValue;
    draw();
  };
  window.addEventListener("pagehide",release);
  view.addEventListener("webglcontextlost",()=>{release();message("GPU 연결이 끊겼습니다. 페이지를 다시 열어 주세요.");});
  el("sample").click();
}catch(err){
  message(err.message);
  document.querySelectorAll("button,input,select").forEach(item=>item.disabled=true);
}
