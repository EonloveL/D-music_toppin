namespace MusicToppin;

/// <summary>
/// 内置播放器页 HTML/JS（纯常量、无 WebView2 依赖，纳入单元测试白名单）。
/// 原生 <audio id='a'> 永不绑定 MediaElementSource；专用 <audio id='normA'> 绑定压限图；开关下首/重播起生效。
/// </summary>
internal static class PlayerAudioPage
{
    public const string Html = @"<!doctype html><html><head><meta charset='utf-8'></head><body style='margin:0;background:#000'>
<audio id='a' preload='auto'></audio>
<audio id='normA' preload='auto'></audio>
<script>
var __ctx=null,__src=null,__comp=null,__trim=null,__boost=null,__lim=null,__master=null,__normEl=null,__compRouted=true,__limActive=true;
var __activeId='a',__lastVol=0.6,__lastSink='',__sinkDone=true,__sinkErr='',__sinkToken=0,__playSeq=0,__playError=0;
function __el(id){return document.getElementById(id);}
function __active(){return __el(__activeId)||__el('a');}
function __isSameOrigin(u){try{if(!u)return false;var p=new URL(u,location.href);return p.origin===location.origin;}catch(e){return false;}}
function __newNormAudio(){
  var old=__el('normA');
  var n=document.createElement('audio'); n.id='normA'; n.preload='auto'; n.volume=1;
  if(old&&old.parentNode){old.parentNode.replaceChild(n,old);}else{document.body.appendChild(n);}
  try{if(old){old.pause();old.removeAttribute('src');old.load();}}catch(e){}
  __normEl=n;
  return n;
}
function __ensureGraph(){
  if(__ctx&&__src&&__master)return true;
  var n=__el('normA'); if(!n)n=__newNormAudio();
  __normEl=n; __normEl.volume=1;
  var ctx=null;
  try{
    var AC=window.AudioContext||window.webkitAudioContext; if(!AC)return false;
    ctx=new AC();
    var src=ctx.createMediaElementSource(n);
    var comp=ctx.createDynamicsCompressor();
    comp.threshold.value=-18; comp.knee.value=18; comp.ratio.value=4; comp.attack.value=0.006; comp.release.value=0.22;
    // 小声压补偿（1.6 与旧实现 0.8×限幅线性段 2 倍等效，保持响度均衡听感量级）
    var trim=ctx.createGain(); trim.gain.value=1.6;
    var boost=ctx.createGain(); boost.gain.value=__lastVol>1?__lastVol:1;
    var lim=ctx.createWaveShaper();
    // WaveShaper 曲线域固定为输入 [-1,1]（输入超 ±1 自动钳到端点软限幅上限 C），
    // 线性区 |x|<=T 保持原样（增益路径 100–200% 真实线性放大，不再被错误加倍）
    var curve=new Float32Array(2049), T=0.75, C=0.95;
    for(var i=0;i<curve.length;i++){
      var x=(i/(curve.length-1))*2-1, ax=Math.abs(x), sg=x<0?-1:1;
      curve[i]=ax<=T?x:sg*(T+(C-T)*(1-Math.exp(-(ax-T)/(C-T))));
    }
    lim.curve=curve; lim.oversample='2x';
    var master=ctx.createGain(); master.gain.value=Math.min(1,__lastVol);
    src.connect(comp); comp.connect(trim); trim.connect(boost); boost.connect(lim); lim.connect(master); master.connect(ctx.destination);
    __ctx=ctx; __src=src; __comp=comp; __trim=trim; __boost=boost; __lim=lim; __master=master; __compRouted=true; __limActive=true;
    return true;
  }catch(e){
    try{if(ctx)ctx.close();}catch(e2){}
    __ctx=null;__src=null;__comp=null;__trim=null;__boost=null;__lim=null;__master=null;
    __newNormAudio();
    return false;
  }
}
function __routeGraph(applyComp){
  if(!__src||!__boost||!__lim||!__master||!__ctx)return;
  var want=!!applyComp;
  var wantLim=want||__lastVol>1.001;
  if(__compRouted===want&&__limActive===wantLim)return;
  try{__src.disconnect();}catch(e){}
  try{__comp.disconnect();}catch(e){}
  try{__trim.disconnect();}catch(e){}
  try{__boost.disconnect();}catch(e){}
  if(want){
    __src.connect(__comp); __comp.connect(__trim); __trim.connect(__boost);
  }else{
    __src.connect(__boost);
  }
  if(wantLim)__boost.connect(__lim); else __boost.connect(__master);
  __compRouted=want; __limActive=wantLim;
}
function setLoudnessNormalize(on){ /* 开关统一下一首/重播起生效，正在播放的曲目不改图 */ }
function ensureLoudnessGraph(){ return __ensureGraph()?true:false; }
function setSink(id, preferNorm){
  window.__sinkErr=''; window.__sinkDone=false;
  var tok=++__sinkToken; window.__lastSink=(id||'');
  var p;
  if(preferNorm){
    if(!__ctx||!__ctx.setSinkId){window.__sinkDone=true;window.__sinkErr='AudioContext.setSinkId unsupported';return tok;}
    try{p=__ctx.setSinkId(window.__lastSink||'');}catch(e){window.__sinkDone=true;window.__sinkErr=String(e);return tok;}
  }else{
    var a=__el('a');
    if(!a||!a.setSinkId){window.__sinkDone=true;window.__sinkErr='unsupported';return tok;}
    try{p=a.setSinkId(window.__lastSink||'default');}catch(e){window.__sinkDone=true;window.__sinkErr=String(e);return tok;}
  }
  Promise.resolve(p).then(function(){
    if(tok===__sinkToken){window.__sinkErr='';window.__sinkDone=true;}
  }).catch(function(e){
    if(tok===__sinkToken){window.__sinkErr=String(e||'sink failed');window.__sinkDone=true;}
  });
  return tok;
}
function __playNow(el,seq){
  if(seq!==__playSeq)return;
  window.__playError=0;
  var p=el.play();
  if(p&&p.catch)p.catch(function(){if(seq===__playSeq&&el===__active())window.__playError=1;});
}
function playAudio(u,useNorm,applyComp,startAt,startPaused){
  window.__playError=0;
  var seq=++__playSeq, chosen=null, isNorm=false;
  var wantComp=(typeof applyComp==='boolean')?applyComp:!!useNorm;
  if(useNorm&&__isSameOrigin(u)&&__ensureGraph()){chosen=__normEl;__activeId='normA';isNorm=true;__routeGraph(wantComp);}
  if(!chosen){chosen=__el('a');__activeId='a';isNorm=false;}
  var other=isNorm?__el('a'):__el('normA');
  if(other){try{other.pause();other.removeAttribute('src');other.load();}catch(e){}}
  try{chosen.volume=isNorm?1:Math.min(1,__lastVol);}catch(e){}
  if(isNorm){if(__boost)__boost.gain.value=__lastVol>1?__lastVol:1;if(__master)__master.gain.value=Math.min(1,__lastVol);if(__ctx&&__ctx.state==='suspended')__ctx.resume().catch(function(){});}
  else if(__ctx&&__ctx.state==='running'){try{__ctx.suspend().catch(function(){});}catch(e){}}
  try{chosen.src=u;}catch(e){window.__playError=1;return isNorm;}
  var at=Number(startAt);
  if(isFinite(at)&&at>0){try{chosen.currentTime=at;}catch(e){}}
  if(startPaused){try{chosen.pause();}catch(e){}}
  else{__playNow(chosen,seq);}
  return isNorm;
}
function pauseAudio(){__playSeq++;window.__playError=0;var a=__active();try{a.pause();}catch(e){}}
function resumeAudio(){window.__playError=0;var a=__active();var seq=++__playSeq;if(__activeId==='normA'&&__ctx&&__ctx.state==='suspended'){try{__ctx.resume().catch(function(){});}catch(e){}}try{var p=a.play();if(p&&p.catch)p.catch(function(){if(seq===__playSeq&&a===__active())window.__playError=1;});}catch(e){window.__playError=1;}}
function stopAudio(){__playSeq++;window.__playError=0;var ids=['a','normA'];for(var i=0;i<ids.length;i++){var el=__el(ids[i]);if(el){try{el.pause();el.removeAttribute('src');el.load();}catch(e){}}}if(__ctx&&__ctx.state==='running'){try{__ctx.suspend().catch(function(){});}catch(e){}}}
function seekTo(t){var a=__active();try{a.currentTime=t;}catch(e){}}
function setVolume(v){__lastVol=Math.max(0,Math.min(2,v));var a=__el('a');if(a)a.volume=Math.min(1,__lastVol);var n=__normEl||__el('normA');if(n)n.volume=1;if(__boost)__boost.gain.value=__lastVol>1?__lastVol:1;if(__master)__master.gain.value=Math.min(1,__lastVol);if(__ctx&&__src)__routeGraph(__compRouted);}
function listSinks(){window.__sinkList='';if(!navigator.mediaDevices||!navigator.mediaDevices.enumerateDevices){window.__sinkList='unsupported';return;}navigator.mediaDevices.enumerateDevices().then(function(ds){var out=[];for(var i=0;i<ds.length;i++){var d=ds[i];if(d.kind==='audiooutput'&&d.deviceId&&d.deviceId!=='default'&&d.deviceId!=='communications')out.push({id:d.deviceId,name:d.label||('设备 '+(out.length+1))});}window.__sinkList=JSON.stringify(out);}).catch(function(e){window.__sinkList='ERR:'+e;});}
function getState(){var a=__active();return JSON.stringify({t:a.currentTime||0,d:a.duration||0,p:a.paused,e:(a.error?a.error.code:(window.__playError?1:0)),ended:a.ended});}
</script></body></html>";
}

/// <summary>
/// 播放路由与设备切换的纯判断函数（供 WebView2Player 调用，并可在离线单元测试中直接执行）。
/// </summary>
internal static class PlayerAudioRouting
{
    /// <summary>暂停/继续/重播/seek 等控制是否允许执行：准备新歌的过渡窗口内禁止把控制落到旧元素或写入错位的暂停标志。</summary>
    public static bool CanControlPlayback(bool ready, bool playTransitioning, bool hasCurrent)
    {
        return ready && !playTransitioning && hasCurrent;
    }

    /// <summary>刷新直链后的延迟重播是否仍有资格执行：期望 token 必须非零且等于当前播放 token（期间无 Stop/新 Play 抢占）。</summary>
    public static bool CanResumeRefreshRewind(int expectedToken, int currentToken)
    {
        return expectedToken != 0 && expectedToken == currentToken;
    }

    /// <summary>当前曲是否需要走同源 Web Audio 路由：开启响度均衡，或音量大于 100% 需要软件增益时。</summary>
    public static bool NeedsWebAudioPath(bool loudnessNormalize, float volume)
    {
        return loudnessNormalize || volume > 1.001f;
    }

    /// <summary>重播是否需要全量重新起播换路：仅当期望的响度均衡开关与当前实际发声路由不同才需要；一致则直接 seek 回 0 秒。</summary>
    public static bool ShouldReloadForRewind(bool activeUseNorm, bool loudnessNormalize)
    {
        return activeUseNorm != loudnessNormalize;
    }

    /// <summary>重播换路判断（同时考虑响度压限与 &gt;100% 增益路由）。</summary>
    public static bool ShouldReloadForRewind(bool activeUseWebAudio, bool activeCompOn, bool wantWebAudio, bool wantCompOn)
    {
        return activeUseWebAudio != wantWebAudio || (wantWebAudio && activeCompOn != wantCompOn);
    }

    /// <summary>
    /// 播放中调音量是否需要跨路由换路：仅关闭响度均衡时，&gt;100% 纯增益与 ≤100% 直连之间切换才换路。
    /// 开启响度均衡时路由固定走 Web Audio（音量变化只改增益，不换路）；返回 false。
    /// </summary>
    public static bool ShouldSwitchRouteForVolume(bool activeUseWebAudio, bool loudnessNormalize, float newVolume)
    {
        if (loudnessNormalize) return false;
        return (newVolume > 1.001f) != activeUseWebAudio;
    }

    /// <summary>均衡路径的 AudioContext.setSinkId 失败（不支持/被拒）时，应回退原生直连元素播放以保住原选输出设备。</summary>
    public static bool ShouldFallbackDirectOnNormSinkFailure(bool useNorm, bool sinkOk)
    {
        return useNorm && !sinkOk;
    }

    /// <summary>解析 ExecuteScriptAsync(playAudio(...)) 的返回值（JS bool 序列化为 JSON true/false）。</summary>
    public static bool ParsePlayAudioIsNorm(string scriptReturn)
    {
        return string.Equals((scriptReturn ?? "").Trim(), "true", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>解析 setSink 单次原子轮询脚本返回值：只有属于本次 token 且 Promise 已 settle（DONE:...）才返回 true，否则 WAIT 返回 false。</summary>
    public static bool TryParseSinkPoll(string scriptReturn, out string error)
    {
        error = null;
        var text = (scriptReturn ?? "").Trim();
        if (!text.StartsWith("DONE:", System.StringComparison.Ordinal)) return false;
        error = text.Substring(5);
        return true;
    }
}
