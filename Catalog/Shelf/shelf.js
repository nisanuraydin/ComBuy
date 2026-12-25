'use strict';
const $=id=>document.getElementById(id),send=t=>window.chrome.webview.postMessage(t);
const money=new Intl.NumberFormat('tr-TR',{minimumFractionDigits:2,maximumFractionDigits:2});
const norm=s=>String(s||'').toLocaleLowerCase('tr').replaceAll('ı','i');
const logos={migros:'migros',a101:'a101',bim:'bim','şok':'sok'};
const el=(tag,c,t)=>{const a=document.createElement(tag);if(c)a.className=c;if(t!=null)a.textContent=t;return a};
const button=(c,t,fn)=>{const b=el('button',c,t);b.onclick=fn;return b};
let stores=[],items=[],s={},active=[],shown;
const sync=()=>send('state:'+JSON.stringify(s));
function step(){s.y=scrollY;sync();send('step')}
function photo(p,c){
 const img=el('img',c);
 img.alt=p.name;
 img.loading='lazy';
 const fail=()=>img.replaceWith(el('span',c+' missing',c?'Görsel yok':'•'));
 img.onerror=fail;
 if(!/^\d{8,14}$/.test(p.code||''))return el('span',c+' missing',c?'Görsel yok':'•');
 img.src='https://'+(p.local?'localproducts':'products')+'.example/'+p.code+'.jpg';
 return img;
}
function selectMarket(m){
 if(s.market===m.id)return;
 step();s={market:m.id,sort:s.sort};scrollTo(0,0);draw()
}
function draw(){
 const m=stores.find(x=>x.id===s.market)||stores[0];
 if(!m){$('grid').textContent='Henüz kayıtlı market yok.';return}
 s.market=m.id;
 $('markets').replaceChildren();
 for(const x of stores){
  const count=items.filter(p=>p.offers.some(o=>o.market===x.id)).length;
  const b=button('store'+(x===m?' on':''),'',()=>selectMarket(x));
  b.setAttribute('aria-label',x.name+' · '+count+' ürün');b.setAttribute('aria-pressed',String(x===m));
  const k=norm(x.name);
  if(logos[k]){const a=el('img');a.alt=x.name;a.src=logos[k]+'.svg';b.append(a)}
  else if(k==='carrefoursa'){let w=el('span','word','Carrefour');w.append(el('em','','SA'));b.append(w)}
  else b.append(el('span','word',x.name));
  b.append(el('small','',count+' ürün'));$('markets').append(b)
 }
 active=items.map(p=>({...p,offer:p.offers.find(o=>o.market===m.id)})).filter(p=>p.offer);
 $('title').textContent=m.name+' rafları';
 $('query').value=s.q||'';
 $('sort').value=s.sort||'';
 const brands=[...new Set(active.map(p=>p.brand).filter(Boolean))].sort((a,b)=>a.localeCompare(b,'tr'));
 $('brand').replaceChildren(new Option('Tüm markalar',''),...brands.map(x=>new Option(x,x)));
 if(!brands.includes(s.brand))s.brand='';
 $('brand').value=s.brand;
 const cats=['',...new Set(active.map(p=>p.category).filter(Boolean))];
 if(!cats.includes(s.cat))s.cat='';
 $('cats').replaceChildren();
 for(const c of cats){
  const b=button('cat','',()=>{if(s.cat===c)return;step();s.cat=c;render()});
  b.dataset.cat=c;
  b.append(c?photo(active.find(p=>p.category===c),''):el('span','dots','⊞'),document.createTextNode(c||'Tümü'));$('cats').append(b)
 }
 render();
 $('cats').querySelector('.on')?.scrollIntoView({block:'nearest',inline:'nearest'});
 $('markets').querySelector('.on')?.scrollIntoView({block:'nearest',inline:'nearest'});
 if(s.detail!=null){const p=active.find(p=>p.id===s.detail);if(p)detail(p,false);else s.detail=null}
 if(s.detail==null && $('modal').open)$('modal').close();
 scrollTo(0,s.y||0);sync()
}
function render(){
 for(const b of $('cats').children)b.classList.toggle('on',b.dataset.cat===s.cat);
 $('sale').classList.toggle('on',!!s.sale);
 $('sale').setAttribute('aria-pressed',!!s.sale);
 const q=norm(s.q).trim();
 const list=active.filter(p=>(!s.sale||p.offer.sale)&&(!s.brand||p.brand===s.brand)&&(!s.cat||s.cat===p.category)&&norm([p.name,p.brand,p.code].join(' ')).includes(q));
 list.sort((a,b)=>{
  const byName=a.name.localeCompare(b.name,'tr');
  if(s.sort==='asc')return a.offer.price-b.offer.price||byName;
  if(s.sort==='desc')return b.offer.price-a.offer.price||byName;
  if(s.sort==='az')return byName;
  if(s.sort==='za')return -byName;
  return Number(b.offer.sale)-Number(a.offer.sale)||byName;
 });
 $('total').textContent=list.length+' ürün';
 const grid=$('grid');grid.replaceChildren();
 if(!list.length)grid.append(el('p','empty',active.length?'Bu filtrelere uyan ürün yok. Filtreleri temizleyerek tekrar dene.':'Bu market için henüz fiyat kaydı yok.'));
 for(const p of list){
  const card=el('article','product'),view=button('detail','',()=>detail(p,true));
  view.setAttribute('aria-label',p.name+' ürün bilgileri');
  view.append(photo(p,'photo'));
  if(p.offer.sale)view.append(el('span','badge','İndirimli'));
  view.append(el('small','meta',[p.brand,p.amount].filter(Boolean).join('  ·  ')),el('strong','',p.name));
  const f=el('footer');f.append(el('span','price',money.format(p.offer.price)+' TL'),button('btn green','+ Listeye ekle',()=>send('add:'+p.key)));
  card.append(view,f);grid.append(card)
 }
 sync()
}
function detail(p,record){
 if(record)step();shown=p;s.detail=p.id;sync();
 $('crumb').textContent=stores.find(x=>x.id===s.market).name+'   /   '+p.category;
 const info=el('div');info.append(el('small','',[p.brand,p.amount].filter(Boolean).join('  ·  ')),el('h2','',p.name),el('p','muted','Barkod  '+(p.code||'—')),el('b','price',money.format(p.offer.price)+' TL'));
 $('hero').replaceChildren(photo(p,'photo'),info);
 $('food').textContent='Open Food Facts bilgileri yükleniyor…';
 $('add').onclick=()=>send('add:'+p.key);
 if(!$('modal').open)$('modal').showModal();$('modal').scrollTop=0;send('food:'+p.key)
}
function food(msg){
 if(!shown||shown.code!==msg.code)return;
 let p;try{p=JSON.parse(msg.data).product}catch{}
 const box=$('food');box.replaceChildren();
 const n=p?.nutriments||{}, stats=el('section');
 for(const [key,name,unit] of [['energy-kcal','Enerji','kcal'],['proteins','Protein','g'],['fat','Yağ','g'],['carbohydrates','Karbonhidrat','g'],['sugars','Şeker','g'],['salt','Tuz','g']]){
 const value=n[key+'_100g'];if(value==null||value===''||!Number.isFinite(+value))continue;
 const b=el('b','',(+value).toLocaleString('tr-TR')+' '+unit);b.prepend(el('small','',name));stats.append(b)
 }
 if(stats.children.length)box.append(el('b','','Besin değerleri  ·  100 g / 100 ml'),stats);
 if(/^[a-e]$/i.test(p?.nutriscore_grade))box.append(el('p','','Nutri-Score  '+p.nutriscore_grade.toUpperCase()));
 const ing=p?.ingredients_text_tr||p?.ingredients_text;
 if(ing)box.append(el('b','','İçindekiler'),el('p','',ing));
 if(p?.allergens_tags?.length)box.append(el('b','','Bildirilen alerjenler'),el('p','',p.allergens_tags.map(t=>({'en:milk':'Süt','en:gluten':'Gluten','en:eggs':'Yumurta','en:soybeans':'Soya','en:peanuts':'Yer fıstığı','en:nuts':'Sert kabuklu yemişler','en:sesame-seeds':'Susam','en:fish':'Balık','en:mustard':'Hardal','en:celery':'Kereviz'}[t]||t.replace(/^[a-z]+:/,''))).join(', ')));
 if(!box.children.length)box.append(el('p','',msg.data?'Bu ürünün içerik ve besin değerleri kayıtlı değil.':'Ürün bilgisine ulaşılamadı.'));
 box.append(el('small','muted','Open Food Facts'+(msg.cached?' · Kayıtlı bilgiler':'')+'  •  Eksik bilgiler olabilir. Alerjenler için ambalajı kontrol et.'))
}
$('query').oninput=e=>{s.q=e.target.value;render()};
$('sort').onchange=e=>{step();s.sort=e.target.value;render()};
$('brand').onchange=e=>{step();s.brand=e.target.value;render()};
$('sale').onclick=()=>{step();s.sale=!s.sale;render()};
$('reset').onclick=()=>{step();s={market:s.market};draw()};
$('close').onclick=()=>send('back');
$('modal').oncancel=e=>{e.preventDefault();send('back')};
$('modal').onclose=()=>{shown=null;s.detail=null;sync()};
$('compare').onclick=()=>send('prices');
$('cats').onwheel=e=>{if($('cats').scrollWidth>$('cats').clientWidth&&e.deltaY){e.preventDefault();$('cats').scrollLeft+=e.deltaY}};
window.addEventListener('scroll',()=>{if(!$('modal').open){s.y=scrollY;sync()}});
window.chrome.webview.addEventListener('message',({data})=>{
 if(data.kind==='food'){food(data);return}
 if(data.kind==='catalog'){stores=data.markets;items=data.items}
 s=JSON.parse(data.state);draw();
 requestAnimationFrame(()=>requestAnimationFrame(()=>send('painted')))
});
send('ready');
