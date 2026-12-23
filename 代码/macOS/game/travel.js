// Coordinates are normalized longitude and inverted latitude on the local world map.
const cities = window.cityIndex.trim().split(/\r?\n/).map(line => {
  const [name, alias, country, x, y] = line.split('\t');
  return { name, alias, country, x: +x, y: +y };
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
  let db, stops, photoUrl, resize, back, turn;
  let scale = 1, cx = .5, cy = .5;
  const release = () => {
    resize?.disconnect();
    if (photoUrl) URL.revokeObjectURL(photoUrl);
    photoUrl = null;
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
    const citiesBar = node('div', content, '', 'place-strip');
    if (!stops.length) citiesBar.textContent = '搜索城市，或点地图留下第一枚图钉。滚轮缩放，拖动地图。';
    const thread = node('canvas', plane);
    const labels = [
      ['北 美 洲', .211, .226], ['南 美 洲', .337, .561], ['欧 洲', .538, .213],
      ['非 洲', .553, .455], ['亚 洲', .751, .241], ['大 洋 洲', .872, .647], ['南 极 洲', .544, .961],
    ];
    for (const [text, x, y] of labels) {
      const label = node('span', plane, text, 'continent');
      Object.assign(label.style, { left: x*100+'%', top: y*100+'%' });
    }
    for (const stop of stops) {
      const pin = button(plane, '', () => album(stop), 'map-pin');
      pin.setAttribute('aria-label', stop.name);
      pin.title = stop.name;
      node('span', pin, stop.name);
      Object.assign(pin.style, { left: stop.x*100+'%', top: stop.y*100+'%' });
      button(citiesBar, stop.name + '  ·  ' + stop.photos.length + ' 张', () => album(stop));
    }

    let w, h, drag;
    function draw() {
      const vw = view.clientWidth, vh = view.clientHeight;
      w = Math.min(vw, vh * 2) * scale;
      if (!w) return;
      h = w / 2;
      const keep = (c, edge) => edge >= .5 ? .5 : Math.max(edge, Math.min(1 - edge, c));
      cx = keep(cx, vw / (2*w));
      cy = keep(cy, vh / (2*h));
      const left = vw/2 - cx*w, top = vh/2 - cy*h;
      Object.assign(plane.style, { width: w+'px', height: h+'px', left: left+'px', top: top+'px' });
      plane.classList.toggle('zoomed', scale >= 3);
      thread.width = vw;
      thread.height = vh;
      Object.assign(thread.style, { left: -left+'px', top: -top+'px' });
      const pen = thread.getContext('2d');
      pen.strokeStyle = '#7d2f2e'; pen.lineWidth = 2; pen.setLineDash([5, 4]);
      stops.forEach((p, i) => {
        const previous = stops[i-1];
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
      const occupied = [];
      for (const tag of plane.querySelectorAll('.map-pin span')) {
        tag.hidden = false;
        const rect = tag.getBoundingClientRect();
        tag.hidden = occupied.some(r => rect.left < r.right && rect.right > r.left && rect.top < r.bottom && rect.bottom > r.top);
        if (!tag.hidden) occupied.push(rect);
      }
    }
    function zoom(factor, dx = 0, dy = 0) {
      const next = Math.max(1, Math.min(32, scale*factor));
      cx += dx * (1 - scale/next) / w;
      cy += dy * (1 - scale/next) / h;
      scale = next;
      draw();
    }
    button(tools, '−', () => zoom(.5));
    button(tools, '＋', () => zoom(2));
    button(tools, '看全图', () => { scale = 1; draw(); });
    button(tools, stops.length ? '＋ 添加地点' : '＋ 添加第一站', () => findPlace(null), 'primary');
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
      drag.moved = true;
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
        if (!session.signal.aborted && panel.isConnected) { cx = x; cy = y; album(stop); }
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

  function album(stop, start = 0) {
    const tools = layout(stop.name, board);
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
    const status = node('small', nav, '照片仅保存在这台电脑上');
    turn = delta => {
      if (!count) {
        frame.textContent = '添加照片，收藏这一站的回忆';
        page.textContent = '暂无照片';
        return;
      }
      at = (at + delta + count) % count;
      if (photoUrl) URL.revokeObjectURL(photoUrl);
      photoUrl = URL.createObjectURL(stop.photos[at]);
      frame.replaceChildren();
      const photo = node('img', frame);
      photo.alt = stop.name + ' 第 ' + (at+1) + ' 张照片';
      photo.src = photoUrl;
      page.textContent = (at+1) + ' / ' + count;
    };
    turn(0);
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
          await accessPlaces(db, updated);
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
    stops = await accessPlaces(db);
    if (!session.signal.aborted) board();
  } catch {
    if (!session.signal.aborted) content.textContent = '无法打开旅行相册，请检查本地存储权限。';
  }
}
