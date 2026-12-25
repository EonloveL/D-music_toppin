
const fs = require('fs');
const vm = require('vm');
const assert = require('assert');

const code = fs.readFileSync(process.argv[2], 'utf8');

function makeWorld(opts) {
  opts = opts || {};
  const elements = {};
  const ctxList = [];
  const allCreated = [];
  let ctxCount = 0;
  let mediaSourceCount = 0;
  let boundElement = null;
  let aBoundCount = 0;

  function createAudio(id) {
    const el = {
      id: id || '',
      tagName: 'AUDIO',
      preload: '',
      volume: 1,
      src: '',
      currentTime: 0,
      duration: 180,
      paused: true,
      ended: false,
      error: null,
      parentNode: null,
      setSinkCalls: [],
      setSinkBehavior: null, // fn(id) => Promise
      playImpl: null,
      loadCalls: 0,
      pause() { this.paused = true; },
      load() { this.loadCalls++; },
      removeAttribute(name) { if (name === 'src') this.src = ''; },
      play() {
        if (this.playImpl) return this.playImpl(this);
        this.paused = false;
        return Promise.resolve();
      },
      setSinkId(id) {
        this.setSinkCalls.push(id);
        if (this.setSinkBehavior) return this.setSinkBehavior(id);
        return Promise.resolve();
      }
    };
    el.parentNode = {
      replaceChild(n, old) {
        elements[old.id] = n;
        n.id = old.id;
        n.parentNode = el.parentNode;
      }
    };
    allCreated.push(el);
    return el;
  }

  elements['a'] = createAudio('a');
  elements['normA'] = createAudio('normA');

  const document = {
    getElementById(id) { return elements[id] || null; },
    createElement(tag) { return tag === 'audio' ? createAudio('') : { tagName: tag.toUpperCase() }; },
    body: { appendChild(n) { elements[n.id || 'unnamed'] = n; } }
  };

  class FakeAudioContext {
    constructor() {
      ctxCount++;
      this.state = 'running';
      this.destination = { name: 'destination' };
      this.nodes = [];
      this.ctx = this;
      const self = this;
      this.setSinkBehavior = null;
      this.sinkCalls = [];
      this.suspendCalls = 0;
      this.resumeCalls = 0;
      this.closeCalls = 0;
      ctxList.push(this);
      this.compressor = null;
      this.master = null;
    }
    createMediaElementSource(el) {
      mediaSourceCount++;
      if (boundElement === el) throw new Error('InvalidStateError: same element already bound');
      if (el === elements['a']) aBoundCount++;
      boundElement = el;
      el.__boundToGraph = true;
      const node = { kind: 'src', el: el, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(node);
      this.srcNode = node;
      return node;
    }
    createDynamicsCompressor() {
      const n = { kind: 'comp', threshold: { value: 0 }, knee: { value: 0 }, ratio: { value: 0 }, attack: { value: 0 }, release: { value: 0 }, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); this.compressor = n; return n;
    }
    createGain() {
      const n = { kind: 'gain', gain: { value: 1 }, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); return n;
    }
    createWaveShaper() {
      if (sandbox.__failNextWaveShaper) { sandbox.__failNextWaveShaper = false; throw new Error('simulated WaveShaper failure'); }
      const n = { kind: 'ws', curve: null, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); return n;
    }
    setSinkId(id) {
      this.sinkCalls.push(id);
      if (opts.noCtxSetSinkId) return undefined; // simulate unsupported via caller branch check
      if (this.setSinkBehavior) return this.setSinkBehavior(id);
      return Promise.resolve();
    }
    suspend() { this.state = 'suspended'; this.suspendCalls++; return Promise.resolve(); }
    resume() { this.state = 'running'; this.resumeCalls++; return Promise.resolve(); }
    close() { this.state = 'closed'; this.closeCalls++; return Promise.resolve(); }
  }

  const sandbox = {
    AudioContext: opts.noAudioContext ? undefined : FakeAudioContext,
    __sinkList: '',
    console,
    URL,
    Float32Array,
    Math,
    JSON,
    String,
    Number,
    Promise,
    setTimeout,
    clearTimeout,
    document,
    window: null,
    navigator: { mediaDevices: { enumerateDevices: () => Promise.resolve([]) } },
    location: { href: 'http://127.0.0.1:49999/player.html', origin: 'http://127.0.0.1:49999' }
  };
  sandbox.window = sandbox; // 浏览器语义：window === globalThis
  sandbox.global = sandbox;
  vm.createContext(sandbox);
  vm.runInContext(code, sandbox, { filename: 'player.js' });

  // 计算当前实际可听到的等效输出电平（0 = 静音）。
  // 遵循规范：一旦元素被 createMediaElementSource 绑定，元素直连输出被永久改道到图，直连增益为 0；
  // 跨源且无 CORS 的媒体进入 MediaElementSource 时输出被规范强制置 0。
  function heardGain() {
    const a = elements['a'];
    let gain = 0;
    if (!a.paused && a.src) {
      // 若 a 被绑定过则直连输出为 0（图中贡献另算）
      if (!a.__boundToGraph) gain += a.volume;
    }
    if (sandbox.__ctx && sandbox.__src) {
      const ctx = sandbox.__ctx;
      const el = sandbox.__src.el;
      if (!el.paused && el.src && ctx.state === 'running') {
        const sameOrigin = (() => { try { return new URL(el.src, sandbox.location.href).origin === sandbox.location.origin; } catch (e) { return false; } })();
        if (sameOrigin && sandbox.__master) gain += sandbox.__master.gain.value * 1.0;
      }
    }
    return gain;
  }

  sandbox.AudioContext = opts.noAudioContext ? undefined : FakeAudioContext;

  return { sandbox, elements, heardGain, stats: () => ({ ctxCount, mediaSourceCount, aBoundCount }) };
}

(async function main() {
  // 场景 1：默认 OFF 跨源直连不建图、可听；中途开均衡 -> 下首代理有声；再关均衡 -> 下首跨源直连必须恢复声音（AN-01 回归）
  const w = makeWorld();
  const s = w.sandbox;
  s.playAudio('https://cdn.example.com/song1.mp3', false);
  assert.strictEqual(s.__ctx, null, 'OFF 不应建 AudioContext');
  assert.strictEqual(w.elements.a.paused, false);
  assert(w.heardGain() > 0, '初始 OFF 跨源应有声');

  // 播放中切换开关（下首生效）：当前仍在 a 上，不应中途换元素
  s.setLoudnessNormalize(true);
  assert.strictEqual(s.__activeId, 'a', '开关不得中途改当前播放路径');

  // 下一首 ON：同源代理走 normA
  s.playAudio('http://127.0.0.1:49999/audio?k=tok123456789012', true);
  assert.strictEqual(s.__activeId, 'normA', '开启均衡下首应使用 normA');
  assert.strictEqual(w.elements.normA.paused, false);
  assert.strictEqual(w.elements.normA.volume, 1, 'normA 元素音量固定 1，主音量后置 MasterGain');
  assert.strictEqual(w.elements.a.paused, true, '切到 normA 后原生 a 必须停止');
  assert(w.heardGain() > 0, 'norm 图播放应有声');

  // 播放中关均衡 -> 当前曲不变路由；再下一首跨源 OFF 必须走原生 a 且有声音
  s.setLoudnessNormalize(false);
  assert.strictEqual(s.__activeId, 'normA', '关均衡同样下首生效');
  s.playAudio('https://cdn.example.com/song2.mp3', false);
  assert.strictEqual(s.__activeId, 'a');
  assert.strictEqual(w.elements.a.paused, false);
  assert.strictEqual(w.elements.normA.paused, true, '切回直连后旧 normA 必须停止');
  assert.strictEqual(w.elements.normA.src, '', '切回直连后旧 normA src 必须卸载');
  assert.strictEqual(w.elements.a.__boundToGraph || false, false, '原生 #a 绝不能被 createMediaElementSource 绑定');
  assert(w.heardGain() > 0, 'AN-01: 开过均衡再关闭后，跨源下一首必须有声');
  assert.strictEqual(s.__ctx.state, 'suspended', '直连模式下 AudioContext 应 suspend 省电');

  // 场景 2：连续 20 次开关切换不累积 AudioContext/节点、不并联双路径
  for (let i = 0; i < 20; i++) {
    const on = (i % 2 === 0);
    s.playAudio(on ? 'http://127.0.0.1:49999/audio?k=k' + i : 'https://cdn.example.com/cross' + i + '.mp3', on);
    assert(w.heardGain() > 0, '第 ' + i + ' 次切换后应有声 (on=' + on + ')');
    if (on) assert.strictEqual(w.elements.a.paused, true, 'norm 播放时 a 不得同时响');
    else assert.strictEqual(w.elements.normA.paused, true, '直连播放时 normA 不得同时响');
  }
  assert.strictEqual(w.stats().ctxCount, 1, '20 次开关只建 1 个 AudioContext');
  assert.strictEqual(w.stats().mediaSourceCount, 1, 'MediaElementSource 只创建 1 次');

  // 场景 3：非 norm 或跨源 URL 传 useNorm=true 时安全回退原生 a，绝不送入图静音
  s.playAudio('https://cdn.example.com/direct-cross.mp3', true);
  assert.strictEqual(s.__activeId, 'a', '跨源 URL 即使误传 useNorm=true 也必须回退直连元素');
  assert(w.heardGain() > 0, '跨源回退直连后必须可听');

  // 场景 4：pause / resume / seek / volume / getState 始终作用于当前活动元素；stop 停两路并 suspend
  s.seekTo(42.5);
  assert(Math.abs(w.elements.a.currentTime - 42.5) < 0.001);
  s.setVolume(0);
  assert.strictEqual(w.elements.a.volume, 0);
  let st = JSON.parse(s.getState());
  assert(Math.abs(st.t - 42.5) < 0.001 && st.p === false);
  s.setVolume(0.37);
  s.pauseAudio();
  assert.strictEqual(w.elements.a.paused, true);
  s.resumeAudio();
  await Promise.resolve();
  assert.strictEqual(w.elements.a.paused, false);

  // 切回 normA 后音量设 0：MasterGain=0，normA 仍 volume=1
  s.playAudio('http://127.0.0.1:49999/audio?k=xyz', true);
  s.setVolume(0);
  assert.strictEqual(w.elements.normA.volume, 1);
  assert.strictEqual(s.__master.gain.value, 0, '0 音量在 MasterGain 上精确为 0');
  s.pauseAudio();
  assert.strictEqual(w.elements.normA.paused, true);
  s.resumeAudio();
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(w.elements.normA.paused, false);

  // 场景 5：__playSeq 防旧 play promise reject 误伤新歌
  s.setVolume(0.5);
  let rejectOld;
  w.elements.normA.playImpl = () => new Promise((_, rej) => { rejectOld = rej; });
  s.playAudio('http://127.0.0.1:49999/audio?k=old', true); // seq N 尚未 resolve，playImpl 挂起
  w.elements.a.playImpl = null;
  s.playAudio('https://cdn.example.com/new.mp3', false);  // seq N+1 切到 a
  rejectOld(new Error('AbortError: interrupted by new load'));
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(s.__playError, 0, '旧元素迟到的 play reject 绝不能污染当前新歌状态');
  st = JSON.parse(s.getState());
  assert.strictEqual(st.e, 0);

  // 当前活动元素 play reject 则如实上报 e=1
  w.elements.a.playImpl = () => Promise.reject(new Error('NotAllowedError'));
  s.playAudio('https://cdn.example.com/blocked.mp3', false);
  await new Promise(r => setTimeout(r, 5));
  st = JSON.parse(s.getState());
  assert.strictEqual(st.e, 1, '当前曲 play 被拒应产生 error=1 供 C# 回退备用/报错');
  w.elements.a.playImpl = null;

  // 场景 6：stopAudio 同时停掉两路并卸载 src、suspend ctx
  s.stopAudio();
  assert.strictEqual(w.elements.a.paused, true);
  assert.strictEqual(w.elements.normA.paused, true);
  assert.strictEqual(w.elements.a.src, '');
  assert.strictEqual(w.elements.normA.src, '');
  assert.strictEqual(s.__ctx.state, 'suspended');

  // 场景 7：setSink 以真正发声出口为准（AN-04）
  // norm 路径：ctx.setSinkId reject，即使 a.setSinkId resolve 也必须报 __sinkErr
  const directRetTok = s.setSink('probe-tok', false);
  assert.strictEqual(typeof directRetTok, 'number', 'setSink 必须返回数值 token 供 C# 按 token 轮询');
  s.playAudio('http://127.0.0.1:49999/audio?k=sink1', true);
  s.__ctx.setSinkBehavior = () => Promise.reject(new Error('NotAllowedError: ctx sink denied'));
  s.setSink('cable-device-id', true);
  await new Promise(r => setTimeout(r, 10));
  assert.strictEqual(s.__sinkDone, true, 'Promise settle 后 __sinkDone 必须为 true');
  assert(s.__sinkErr.length > 0, 'ctx.setSinkId 拒绝必须写入 __sinkErr，不能假成功');

  // norm 路径：不支持 ctx.setSinkId -> 明确报不支持
  const savedSetSink = s.__ctx.setSinkId;
  s.__ctx.setSinkId = undefined;
  s.setSink('cable-device-id', true);
  assert.strictEqual(s.__sinkDone, true);
  assert(s.__sinkErr.length > 0, 'ctx.setSinkId 缺失且选非默认设备时必须报错');
  s.__ctx.setSinkId = savedSetSink;

  // norm 路径：延迟 350ms 才 resolve 的 setSinkId 不被误判提前成功
  s.__ctx.setSinkBehavior = () => new Promise(res => setTimeout(res, 350));
  s.setSink('slow-device', true);
  await new Promise(r => setTimeout(r, 120));
  assert.strictEqual(s.__sinkDone, false, '120ms 时慢 Promise 尚未 settle，__sinkDone 仍应为 false');
  await new Promise(r => setTimeout(r, 300));
  assert.strictEqual(s.__sinkDone, true);
  assert.strictEqual(s.__sinkErr, '');

  // norm 路径默认设备传空串 ''（规范标准值）
  s.__ctx.setSinkBehavior = null;
  s.setSink('', true);
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(s.__ctx.sinkCalls[s.__ctx.sinkCalls.length - 1], '', 'AudioContext 默认设备应传空字符串');

  // 直连路径：a.setSinkId reject 报失败；a resolve 而 ctx reject 不影响直连判断
  w.elements.a.setSinkBehavior = () => Promise.reject(new Error('a sink fail'));
  s.setSink('bad-a', false);
  await new Promise(r => setTimeout(r, 10));
  assert(s.__sinkErr.indexOf('a sink fail') >= 0, '直连路径应以 a.setSinkId 失败为准');

  w.elements.a.setSinkBehavior = () => Promise.resolve();
  s.__ctx.setSinkBehavior = () => Promise.reject(new Error('ctx fail ignored for direct'));
  s.setSink('ok-a', false);
  await new Promise(r => setTimeout(r, 10));
  assert.strictEqual(s.__sinkErr, '', '直连播放以 a 出口为准，ctx 旁路失败不应误报失败');

  // 场景 8：无 AudioContext 环境请求均衡 -> 自动回退原生元素播放且不报错静音
  const w2 = makeWorld({ noAudioContext: true });
  w2.sandbox.playAudio('http://127.0.0.1:49999/audio?k=nograph', true);
  assert.strictEqual(w2.sandbox.__activeId, 'a');
  assert.strictEqual(w2.elements.a.paused, false);
  assert(w2.heardGain() > 0);


  // 场景 9：playAudio 返回真实发声路由布尔值，与 __activeId 始终一致（防 C# _activeUseNorm 漂移）
  assert.strictEqual(typeof s.playAudio, 'function');
  assert.strictEqual(s.playAudio('https://cdn.example.com/ret1.mp3', false), false, '直连播放返回 false');
  assert.strictEqual(s.__activeId, 'a');
  assert.strictEqual(s.playAudio('http://127.0.0.1:49999/audio?k=ret2', true), true, '压限播放返回 true');
  assert.strictEqual(s.__activeId, 'normA');
  assert.strictEqual(s.playAudio('https://cdn.example.com/ret3.mp3', true), false, '跨源误传 useNorm=true 回落 a 并返回 false');
  assert.strictEqual(s.__activeId, 'a');

  // 场景 10：并发 setSink token 保护——旧慢成功 Promise 迟到 resolve 不得覆盖新拒绝留下的 __sinkErr，C# poll 规则只认当前 token
  s.playAudio('http://127.0.0.1:49999/audio?k=sinktok', true);
  s.__ctx.setSinkBehavior = (id) => {
    if (id === 'slow-ok') return new Promise(res => setTimeout(res, 260));
    if (id === 'fast-fail') return new Promise((_, rej) => setTimeout(() => rej(new Error('fast reject')), 30));
    return Promise.resolve();
  };
  const tok1 = s.setSink('slow-ok', true);
  await new Promise(r => setTimeout(r, 15));
  const tok2 = s.setSink('fast-fail', true);
  assert(tok2 > tok1 && typeof tok1 === 'number' && typeof tok2 === 'number', 'setSink token 单调递增且为数值');
  const poll1 = `(function(){if(window.__sinkToken!==${tok1})return 'WAIT';if(!window.__sinkDone)return 'WAIT';return 'DONE:'+(window.__sinkErr||'');})()`;
  const poll2 = `(function(){if(window.__sinkToken!==${tok2})return 'WAIT';if(!window.__sinkDone)return 'WAIT';return 'DONE:'+(window.__sinkErr||'');})()`;
  const evalPoll = (expr) => vm.runInContext(expr, s);
  await new Promise(r => setTimeout(r, 70));
  assert.strictEqual(evalPoll(poll1), 'WAIT', '被取代的旧 token 轮询永远返回 WAIT 不冒领结果');
  const p2Done = evalPoll(poll2);
  assert(p2Done.indexOf('DONE:') === 0 && p2Done.indexOf('fast reject') > 5, '新 token 轮询拿到本次拒绝错误: ' + p2Done);
  await new Promise(r => setTimeout(r, 260));
  assert.strictEqual(s.__sinkErr.indexOf('fast reject') >= 0, true, '旧慢成功迟到 resolve 绝不能清空新失败的 __sinkErr');
  assert.strictEqual(evalPoll(poll1), 'WAIT');

  // 场景 11：建图半途异常（WaveShaper 构造抛错）清理旧 ctx 并换新未绑定 normA，重试成功且原生 a 从未被绑定
  const w3 = makeWorld();
  const s3 = w3.sandbox;
  s3.__failNextWaveShaper = true;
  assert.strictEqual(s3.ensureLoudnessGraph(), false, '首次建图中途抛错应返回 false 而非异常');
  assert.strictEqual(w3.elements.a.paused, true);
  assert.strictEqual(s3.ensureLoudnessGraph(), true, '更换新 normA 后重试建图成功');
  assert.strictEqual(s3.playAudio('http://127.0.0.1:49999/audio?k=afterRetry', true), true);
  assert.strictEqual(s3.__activeId, 'normA');
  assert(w3.heardGain() > 0, '重试建图后压限链可听');
  assert.strictEqual(w3.stats().aBoundCount, 0, '全过程原生 #a 从未传给 createMediaElementSource');
  assert(w3.stats().ctxCount === 2 && w3.stats().mediaSourceCount === 2, '半途失败 ctx 已关闭并各只新建一次（2 ctx / 2 src）');

  console.log('ALL_JS_ASSERTIONS_PASSED');
})().catch(err => {
  console.error(err && err.stack ? err.stack : String(err));
  process.exit(1);
});
