namespace KlangHub.Comfort
{
    internal static class PhonePage
    {
        public const string Html = """
<!doctype html>
<html lang="%LANG%">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">
<meta name="theme-color" content="#0b0a09">
<title>KlangHub</title>
<style>
:root{color-scheme:dark;--ink:#0b0a09;--card:#171513;--line:#2b2723;--ivory:#f3ece1;--slate:#a79d90;--amber:#e8a33d}
*{box-sizing:border-box}
body{margin:0;background:var(--ink);color:var(--ivory);font:16px/1.45 system-ui,sans-serif;padding:20px 16px calc(28px + env(safe-area-inset-bottom));max-width:560px;margin:auto}
h1{font-size:22px;margin:0 0 2px;font-weight:600}
h2{font-size:15px;margin:28px 0 10px;color:var(--slate);font-weight:500}
#track{color:var(--slate);min-height:24px;overflow-wrap:anywhere}
.room{background:var(--card);border:1px solid var(--line);border-radius:16px;padding:14px 16px;margin-top:12px}
.room.on{border-color:var(--amber)}
.top{display:flex;align-items:center;gap:12px}
.name{flex:1;font-weight:600;overflow-wrap:anywhere;min-width:0}
button{font:inherit;color:var(--ivory);background:#221f1b;border:1px solid var(--line);border-radius:12px;min-height:44px;padding:8px 16px}
button.go{background:var(--amber);border-color:var(--amber);color:#1a1206;font-weight:600}
button:focus-visible,input:focus-visible{outline:2px solid var(--amber);outline-offset:2px}
.vol{display:flex;align-items:center;gap:12px;margin-top:8px}
input[type=range]{flex:1;accent-color:var(--amber);height:44px;min-width:0}
output{width:3.2em;text-align:right;font-variant-numeric:tabular-nums;color:var(--slate)}
.row{display:flex;flex-wrap:wrap;gap:10px}
input[type=text]{font:inherit;font-size:24px;letter-spacing:.2em;width:100%;background:var(--card);color:var(--ivory);border:1px solid var(--line);border-radius:12px;padding:12px;margin:8px 0 12px}
#note{color:var(--amber);min-height:24px}
[hidden]{display:none!important}
</style>
</head>
<body>
<h1>KlangHub</h1>
<div id="track"></div>
<div id="note" role="status"></div>
<form id="pair" hidden><label for="code"></label><input id="code" type="text" inputmode="numeric" maxlength="6" autocomplete="off"><button class="go"></button></form>
<main id="main" hidden>
<div id="rooms"></div>
<section id="sceneBox"><h2></h2><div class="row" id="scenes"></div></section>
<section id="sleepBox"><h2></h2><div class="row" id="sleep"></div></section>
</main>
<script>
var T=%TEXTS%,token=localStorage.getItem('klanghub'),held=null,shown='';
function $(id){return document.getElementById(id)}
function el(tag,text,cls){var e=document.createElement(tag);if(text!=null)e.textContent=text;if(cls)e.className=cls;return e}
function call(method,path,headers){return fetch(path,{method:method,headers:Object.assign({'X-Token':token||''},headers||{}),cache:'no-store'})}
function act(path){call('POST',path).then(load,offline)}
function offline(){$('note').textContent=T.offline}
function askCode(){$('main').hidden=true;$('pair').hidden=false}
$('pair').querySelector('label').textContent=T.code;$('pair').querySelector('button').textContent=T.connect;
$('sceneBox').querySelector('h2').textContent=T.scenes;$('sleepBox').querySelector('h2').textContent=T.sleep;
$('pair').onsubmit=function(e){e.preventDefault();call('POST','/pair',{'X-Code':$('code').value.replace(/[^0-9]/g,'')}).then(function(r){
 if(!r.ok){$('note').textContent=T.wrong;return}
 return r.json().then(function(j){token=j.token;localStorage.setItem('klanghub',token);$('note').textContent='';load()})},offline)};
function room(r){
 var c=el('div',null,'room'+(r.playing?' on':'')),t=el('div',null,'top'),b=el('button',r.playing?T.stop:T.start,r.playing?'':'go');
 b.onclick=function(){act((r.playing?'/stop/':'/start/')+encodeURIComponent(r.id))};
 t.append(el('div',r.name,'name'),b);
 var v=el('div',null,'vol'),s=el('input'),o=el('output',r.volume+' %');
 s.type='range';s.min=0;s.max=r.maxVolume;s.value=r.volume;s.setAttribute('aria-label',r.name);
 s.oninput=function(){held=Date.now();o.textContent=s.value+' %'};
 s.onchange=function(){held=null;act('/volume/'+encodeURIComponent(r.id)+'/'+s.value)};
 v.append(s,o);c.append(t,v);return c}
function draw(s){
 $('note').textContent='';$('pair').hidden=true;$('main').hidden=false;$('track').textContent=s.track||'';
 if(held&&Date.now()-held<4000)return;
 var now=JSON.stringify(s);if(now===shown)return;shown=now;
 $('rooms').replaceChildren.apply($('rooms'),s.rooms.map(room));
 $('sceneBox').hidden=!s.scenes.length;
 $('scenes').replaceChildren.apply($('scenes'),s.scenes.map(function(x){var b=el('button',x.name);b.onclick=function(){act('/scene/'+encodeURIComponent(x.id))};return b}));
 var z=s.sleepMinutes!=null?[el('div',T.running.replace('{0}',s.sleepMinutes)),el('button',T.cancel)]:[15,30,60,90].map(function(m){var b=el('button',T.minutes.replace('{0}',m));b.onclick=function(){act('/sleep/'+m)};return b});
 if(s.sleepMinutes!=null)z[1].onclick=function(){act('/sleep/0')};
 $('sleep').replaceChildren.apply($('sleep'),z)}
function load(){if(!token)return askCode();return call('GET','/state').then(function(r){if(r.status===401){token=null;localStorage.removeItem('klanghub');return askCode()}return r.json().then(draw)},offline)}
load();setInterval(function(){if(!document.hidden&&token)load()},2500);
</script>
</body>
</html>
""";
    }
}
