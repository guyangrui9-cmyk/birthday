// Coordinates are normalized longitude and inverted latitude on the local world map.
const cities = window.cityIndex.trim().split(/\r?\n/).map(line => {
  const [name, alias, country, x, y, order] = line.split('\t');
  return { name, alias, country, x: +x, y: +y, order: Number(order) || 0 };
});

function travelStorage() {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open('birthday-room-travel', 1);
    request.onupgradeneeded = () => request.result.createObjectStore('places', { keyPath: 'id', autoIncrement: true });
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

function accessPlaces(db, save) {
  return new Promise((resolve, reject) => {
    const tx = db.transaction('places', save ? 'readwrite' : 'readonly');
    const store = tx.objectStore('places');
    const req = save ? store.put(save) : store.getAll();
    tx.oncomplete = () => resolve(req.result);
    tx.onabort = () => reject(tx.error);
  });
}

async function openTravel(dialog, title, content) {
  const session = new AbortController();
  let db, stops, resize, back, turn, clearCards;
  const tripX = 296.7/360, tripY = 58.45/180;
  let focused = true;
  let scale = 1, cx = .5, cy = .5;
  const release = () => {
    resize?.disconnect();
    clearCards?.();
    clearCards = null;
    turn = null;
  };
  dialog.addEventListener('close', () => {
    session.abort();
    release();
    db?.close();
    dialog.classList.remove('travel');
  }, { once: true });
  dialog.addEventListener('cancel', e => {
    if (back) { e.preventDefault(); back(); }
  }, { signal: session.signal });
  window.addEventListener('keydown', e => {
    if (!dialog.open) return;
    if (turn && ['ArrowLeft', 'ArrowRight'].includes(e.key)) {
      e.preventDefault();
      turn(e.key === 'ArrowLeft' ? -1 : 1);
    }
  }, { signal: session.signal });
  dialog.classList.add('travel');
  content.textContent = '正在打开旅行地图…';

  function node(tag, parent, text = '', cls = '') {
    const el = document.createElement(tag);
    el.textContent = text;
    el.className = cls;
    parent.append(el);
    return el;
  }
  function button(parent, text, click, cls = '') {
    const b = node('button', parent, text, cls);
    b.type = 'button';
    b.onclick = click;
    return b;
  }
  function layout(name, goBack) {
    release();
    title.textContent = name;
    back = goBack;
    content.replaceChildren();
    return node('div', content, '', 'map-tools');
  }
  function board() {
    const tools = layout('我们的旅行足迹', null);
    const view = node('div', content, '', 'map-window');
    const plane = node('div', view, '', 'world-plane');
    const image = node('img', plane);
    image.src = 'assets/map.png';
    image.alt = '世界地图';
    image.draggable = false;
    const east = node('img', plane);
    east.alt = '旅行足迹局部地图';
    east.src = 'assets/east.png';
    east.draggable = false;
    Object.assign(east.style,{ position:'absolute', left:278/3.6+'%', top:48/1.8+'%', width:38/3.6+'%', height:22/1.8+'%' });
    const citiesBar = node('div', content, '', 'place-strip');
    const thread = node('canvas', plane);
    const labels = [
      ['北 美 洲', .211, .226], ['南 美 洲', .337, .561], ['欧 洲', .538, .213],
      ['非 洲', .553, .455], ['亚 洲', .751, .241], ['大 洋 洲', .872, .647], ['南 极 洲', .544, .961],
    ];
    for (const [text, x, y] of labels) {
      const label = node('span', plane, text, 'continent');
      Object.assign(label.style, { left: x*100+'%', top: y*100+'%' });
    }
    let grouped;
    const pins = [];
    const home = () => { focused=true; draw(); };
    for (const stop of stops) {
      const pin = button(plane, '', () => {
        if (grouped && stop.order) { home(); return; }
        const rect=view.getBoundingClientRect(), pt=pin.getBoundingClientRect();
        album(stop,0,[pt.x+pt.width/2-rect.x-rect.width/2,pt.bottom-rect.y-rect.height/2]);
      }, 'map-pin');
      pins.push(pin);
      pin.setAttribute('aria-label', stop.name);
      pin.title = stop.name;
      node('span', pin, stop.name);
      Object.assign(pin.style, { left: stop.x*100+'%', top: stop.y*100+'%' });
      button(citiesBar, stop.name + '  ·  ' + stop.photos.length + ' 张', () => album(stop));
    }

    let w, h, drag;
    function draw() {
      const vw = view.clientWidth, vh = view.clientHeight;
      if (!vw || !vh) return;
      if (focused) {
        cx=tripX; cy=tripY;
        scale=Math.min(32,Math.min(vw/14,vh/8.25)*360/Math.min(vw,2*vh));
      }
      w = Math.min(vw, vh * 2) * scale;
      if (!w) return;
      h = w / 2;
      const keep = (c, edge) => edge >= .5 ? .5 : Math.max(edge, Math.min(1 - edge, c));
      cx = keep(cx, vw / (2*w));
      cy = keep(cy, vh / (2*h));
      const left = vw/2 - cx*w, top = vh/2 - cy*h;
      Object.assign(plane.style, { width: w+'px', height: h+'px', left: left+'px', top: top+'px' });
      plane.classList.toggle('zoomed', scale >= 3);
      const detailed = left+w*278/360<=0 && top+h*48/180<=0 && left+w*316/360>=vw && top+h*70/180>=vh;
      image.style.display=detailed ? 'none' : 'block';
      east.style.display=detailed ? 'block' : 'none';
      grouped = !focused && scale < 7;
      pins.forEach((pin,i) => {
        const stop=stops[i], groupedPin=grouped && stop.order;
        pin.hidden=!!(groupedPin && i);
        if(pin.hidden) return;
        const label=groupedPin ? stops.filter(s=>s.order).length+' 站' : stop.name;
        pin.title=label;
        pin.setAttribute('aria-label',label);
        pin.firstChild.textContent=label;
        // Tilt close pins outwards while keeping each tip on the city.
        const side=stop.name==='泰州'?1:stop.name==='扬州'?-1:0;
        const lean=stop.order && !grouped ? side*Math.max(0,(29-w*(.833056-.831750))/2) : 0;
        pin.style.setProperty('--lean',lean+'px');
        pin.style.setProperty('--turn',Math.asin(lean/16)+'rad');
        pin.style.left=(groupedPin?tripX:stop.x)*100+'%';
        pin.style.top=(groupedPin?tripY:stop.y)*100+'%';
      });
      thread.width = vw;
      thread.height = vh;
      Object.assign(thread.style, { left: -left+'px', top: -top+'px' });
      const pen = thread.getContext('2d');
      pen.strokeStyle = '#7d2f2e'; pen.lineWidth = 2; pen.setLineDash([5, 4]);
      const route=stops.filter(p=>!p.order);
      route.forEach((p, i) => {
        const previous = route[i-1];
        const dx = p.x - previous?.x;
        if (!i) pen.moveTo(left + p.x*w, top + p.y*h);
        else {
          if (Math.abs(dx) > .5) {
            const edge = dx > 0 ? 0 : 1;
            const span = dx - Math.sign(dx);
            const y = previous.y + (span ? (edge - previous.x) / span : 0) * (p.y - previous.y);
            pen.lineTo(left + edge*w, top + y*h);
            pen.moveTo(left + (1-edge)*w, top + y*h);
          }
          pen.lineTo(left + p.x*w, top + p.y*h);
        }
      });
      pen.stroke();
      const visiblePins=pins.filter(p=>!p.hidden);
      const occupied=visiblePins.map(p=>p.getBoundingClientRect());
      const bounds=view.getBoundingClientRect();
      for (const pin of visiblePins) {
        const tag=pin.firstChild;
        tag.hidden=false;
        const options=['扬州','武汉'].includes(tag.textContent)?['left','right']:['right','left'];
        let placed=false;
        for (const side of [...options,'above','below']) {
          tag.className=side;
          const rect=tag.getBoundingClientRect();
          if (rect.left<bounds.left || rect.right>bounds.right || rect.top<bounds.top || rect.bottom>bounds.bottom) continue;
          if (occupied.some(r=>rect.left<r.right && rect.right>r.left && rect.top<r.bottom && rect.bottom>r.top)) continue;
          occupied.push(rect);
          placed=true;
          break;
        }
        tag.hidden=!placed;
      }
    }
    function zoom(factor, dx = 0, dy = 0) {
      focused=false;
      const next = Math.max(1, Math.min(32, scale*factor));
      cx += dx * (1 - scale/next) / w;
      cy += dy * (1 - scale/next) / h;
      scale = next;
      draw();
    }
    button(tools, '−', () => zoom(.5));
    button(tools, '＋', () => zoom(2));
    button(tools, '看全图', () => { focused=false; scale=1; cx=cy=.5; draw(); });
    button(tools, '看足迹', home, 'primary');
    button(tools, '＋ 添加地点', () => findPlace(null));
    view.onwheel = e => {
      e.preventDefault();
      const r = view.getBoundingClientRect();
      zoom(e.deltaY < 0 ? 1.4 : 1/1.4, e.clientX-r.x-r.width/2, e.clientY-r.y-r.height/2);
    };
    view.onpointerdown = e => {
      if (e.button !== 0 || e.target.closest('button') || drag) return;
      drag = { id: e.pointerId, x: e.clientX, y: e.clientY, cx, cy, moved: false };
      view.setPointerCapture(e.pointerId);
    };
    view.onpointermove = e => {
      if (drag?.id !== e.pointerId) return;
      const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
      if (Math.abs(dx)+Math.abs(dy) < 5 && !drag.moved) return;
      drag.moved = true; focused=false;
      cx = drag.cx - dx/w; cy = drag.cy - dy/h; draw();
    };
    view.onpointerup = e => {
      if (drag?.id !== e.pointerId) return;
      const moved = drag.moved;
      drag = null;
      if (moved) return;
      const rect = plane.getBoundingClientRect();
      const x = (e.clientX-rect.x)/w, y = (e.clientY-rect.y)/h;
      if (x >= 0 && x <= 1 && y >= 0 && y <= 1) findPlace({ x, y });
    };
    view.onlostpointercapture = () => { drag = null; };
    resize = new ResizeObserver(draw);
    resize.observe(view);
    draw();
  }

  function findPlace(point) {
    const tools = layout('添加地点', board);
    button(tools, '返回地图', board);
    const panel = node('div', content, '', 'place-picker');
    const label = node('label', panel, point ? '给选中的位置起个名字，或搜索其他城市' : '输入城市名或拼音，选择对应的地点');
    const input = node('input', label);
    input.maxLength = 32;
    const results = node('div', panel);
    const status = node('p', panel);
    let saving = false;
    async function save({ name, x, y }) {
      if (saving) return;
      saving = true;
      try {
        let stop = stops.find(s => s.name === name && s.x === x && s.y === y);
        if (!stop) {
          stop = { name, x, y, photos: [] };
          stop.id = await accessPlaces(db, stop);
          stops.push(stop);
        }
        if (!session.signal.aborted && panel.isConnected) {
          if(!stop.order){ focused=false; cx=x; cy=y; }
          album(stop);
        }
      } catch { status.textContent = '无法保存地点，请检查本地存储空间。'; }
      finally { saving = false; }
    }
    input.oninput = () => {
      results.replaceChildren();
      const q = input.value.trim();
      if (!q) return;
      const term = q.toLowerCase().replace(/(.)市$/, '$1');
      if (point) button(results, q + '  ·  使用图钉位置', () => save({ name: q, ...point }), 'primary');
      const exact = c => +(c.name === term || c.alias.toLowerCase() === term);
      const matches = cities.filter(c => c.name.includes(term) || c.alias.toLowerCase().includes(term))
        .sort((a, b) => exact(b) - exact(a)).slice(0,40);
      for (const city of matches) {
        button(results, city.name + '    ' + city.alias + '  ·  ' + city.country, () => save(city));
      }
      if (!results.children.length) results.textContent = '没有找到城市，可返回地图直接点击位置。';
    };
    input.onkeydown = e => { if (e.key === 'Enter' && !e.isComposing) results.querySelector('button')?.click(); };
    input.focus();
  }

  function album(stop, start = 0, origin) {
    const tools = layout(stop.name+'  ·  旅行相册', board);
    const picker = node('input', tools);
    picker.type = 'file';
    picker.hidden = true;
    picker.multiple = true;
    picker.accept = 'image/jpeg,image/png,image/gif,image/bmp,image/webp';
    const add = button(tools, '＋ 添加照片', () => picker.click(), 'primary');
    button(tools, '返回地图', board);
    const frame = node('div', content, '', 'travel-photo');
    const nav = node('div', content, '', 'place-strip');
    const count = stop.photos.length;
    let at = start;
    button(nav, '‹ 上一张', () => turn(-1)).disabled = count < 2;
    const page = node('span', nav);
    button(nav, '下一张 ›', () => turn(1)).disabled = count < 2;
    const status = node('small', nav, (count>1?'左右拖动翻页  ·  ':'')+'照片仅保存在本机');
    const deck=node('div',frame,'','album-deck');
    const reduce=matchMedia('(prefers-reduced-motion: reduce)').matches;
    const [x,y]=origin || [0,frame.clientHeight*.38];
    const open = reduce ? null : deck.animate([
      {transform:'translate('+x+'px,'+y+'px) scale(.14) rotate(-10deg)',opacity:.2},
      {transform:'translate(0,0) scale(1) rotate(0)',opacity:1}
    ], {duration:455,easing:'cubic-bezier(.18,.8,.23,1)'});
    const visible=new Map();
    let drag, shift=0, animation, target=0;
    clearCards=()=>{
      cancelAnimationFrame(animation);
      open?.cancel();
      for(const card of visible.values()) URL.revokeObjectURL(card.url);
    };
    function drawCards() {
      const active=new Set();
      const side=count>1 ? 1 : 0;
      for(let slot=-side;slot<=side;slot++) {
        const i=(at+slot+count)%count;
        const key=count===2 ? slot+':'+i : i;
        active.add(key);
        let card=visible.get(key);
        if(!card) {
          const wrap=node('figure',deck,'','album-print');
          const photo=node('img',wrap);
          photo.draggable=false;
          photo.alt=stop.name+' 第 '+(i+1)+' 张照片';
          const url=URL.createObjectURL(stop.photos[i]);
          photo.src=url;
          node('figcaption',wrap,stop.name+'　·　'+String(i+1).padStart(2,'0'));
          card={wrap,url};
          visible.set(key,card);
        }
        card.slot=slot;
        card.wrap.setAttribute('aria-hidden',String(slot!==0));
      }
      for(const [key,card] of visible) if(!active.has(key)) {
        card.wrap.remove();
        URL.revokeObjectURL(card.url);
        visible.delete(key);
      }
      page.textContent=(at+1)+' / '+count;
      position(0);
    }
    function position(value) {
      shift=value;
      for(const {wrap,slot} of visible.values()) {
        const distance=slot+value, depth=Math.min(1,Math.abs(distance));
        wrap.style.transform='translate(calc('+distance*39+'cqw + '+distance*42.5+'%),'+depth*16+'px) rotate('+distance*6+'deg) scale('+(1-depth*.15)+')';
        wrap.style.zIndex=depth<=.5 ? 2 : 1;
        wrap.style.opacity=1-depth*.5;
      }
    }
    function finish() {
      cancelAnimationFrame(animation);
      animation=null;
      at=(at-target+count)%count;
      target=0;
      drawCards();
    }
    function settle(direction) {
      if (animation) finish();
      target=direction;
      if (reduce) { finish(); return; }
      const start=performance.now(), from=shift;
      const tick=now=>{
        const t=Math.max(0,Math.min(1,(now-start)/325));
        if(t===1) {finish();return;}
        position(target+(from-target)*(1-t)**3);
        animation=requestAnimationFrame(tick);
      };
      animation=requestAnimationFrame(tick);
    }
    if (!count) {
      page.textContent='暂无照片';
      const empty=button(deck,'',()=>{if(!add.disabled) picker.click();},'postcard');
      node('i',empty,'','landscape');
      node('strong',empty,stop.name);
      node('span',empty,'把这一站的回忆放进相册');
      node('b',empty,'＋ 添加照片');
    } else {
      drawCards();
      if(count>1) {
        frame.classList.add('can-slide');
        turn=delta=>{ if(!drag) {open?.finish(); settle(-delta);} };
        frame.onpointerdown=e=>{
          if(e.button!==0 || drag) return;
          open?.finish();
          if(animation) finish();
          drag={ id:e.pointerId, x:e.clientX, y:e.clientY, side:[...visible.values()].find(c=>c.wrap.contains(e.target))?.slot };
          frame.setPointerCapture(e.pointerId);
        };
        frame.onpointermove=e=>{
          if(drag?.id===e.pointerId)
            position(Math.max(-1,Math.min(1,(e.clientX-drag.x)/(.79*frame.clientWidth))));
        };
        frame.onpointerup=e=>{
          if(drag?.id!==e.pointerId) return;
          const dx=e.clientX-drag.x, dy=e.clientY-drag.y, side=drag.side;
          drag=null;
          if(Math.abs(dx)<5 && Math.abs(dy)<6 && side) turn(side);
          else settle(Math.abs(dx)>Math.min(70,frame.clientWidth*.12) ? Math.sign(dx) : 0);
        };
        frame.onlostpointercapture=e=>{
          if(drag?.id===e.pointerId){drag=null;settle(0);}
        };
      }
    }
    add.focus({ preventScroll: true });
    picker.onchange = async () => {
      add.disabled = true;
      const files = [...picker.files];
      const photos = [];
      try {
        for (const file of files) {
          try {
            const data = new Blob([await file.arrayBuffer()], { type: file.type });
            const bitmap = await createImageBitmap(data);
            bitmap.close();
            photos.push(data);
          } catch { /* Skip unsupported images and keep the rest. */ }
        }
        if (photos.length) {
          const updated = { ...stop, photos: stop.photos.concat(photos) };
          stop.id=await accessPlaces(db, updated);
          stop.photos = updated.photos;
        }
        if (!session.signal.aborted && frame.isConnected) {
          album(stop, photos.length ? count : at);
          if (photos.length !== files.length)
            content.querySelector('small').textContent = (files.length-photos.length) + ' 张照片格式无法读取';
        }
      } catch { status.textContent = '照片未保存，请检查存储空间。'; }
      finally { add.disabled = false; picker.value = ''; }
    };
  }

  try {
    db = await travelStorage();
    if (session.signal.aborted) { db.close(); return; }
    const saved = await accessPlaces(db);
    const featured = cities.filter(c=>c.order).sort((a,b)=>a.order-b.order);
    stops=featured.map(({name,x,y,order})=>{
      const index=saved.findIndex(s=>s.name.replace(/市$/,'')===name && Math.abs(s.x-x)<.0015 && Math.abs(s.y-y)<.003);
      const place=index<0 ? {photos:[]} : saved.splice(index,1)[0];
      return {...place, name, x, y, order};
    }).concat(saved);
    if (!session.signal.aborted) board();
  } catch {
    if (!session.signal.aborted) content.textContent = '无法打开旅行相册，请检查本地存储权限。';
  }
}
