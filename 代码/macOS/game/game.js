const room = document.querySelector('.room');
const canvas = room.querySelector('canvas');
const pixels = canvas.getContext('2d', { alpha: false });
pixels.imageSmoothingEnabled = false;

function loadImage(file) {
  const image = new Image();
  image.src = 'assets/' + file;
  return image;
}
const livingBackground = loadImage('room.png');
const gamingBackground = loadImage('gaming-room.png');
const dog = loadImage('dog.png');
let background = livingBackground;
let inGamingRoom = false;
function resident(name, storageKey, files, x, defaultId) {
  let saved = {};
  try { saved = JSON.parse(localStorage.getItem(storageKey) || '{}') ?? {}; } catch {}
  const outfits = files.map(file => ({ file, name: file.replace(/^\d+-|\.png$/g, '') }));
  const person = {
    name, storageKey, outfits, position: { x, y: .735 }, facing: 1, sideFacing: false, backFacing: false,
    hidden: new Set(Array.isArray(saved.hidden) ? saved.hidden : []),
    save() {
      try {
        localStorage.setItem(storageKey, JSON.stringify({ worn: this.worn.file, hidden: [...this.hidden] }));
      } catch {
        // Keep the current session usable when storage is unavailable.
      }
    },
    wear(outfit) {
      this.worn = outfit;
      if (files === window.myOutfits) {
        this.frames = loadImage('mine/' + outfit.file);
      } else {
        this.player = loadImage('outfits/' + outfit.file);
        this.sidePlayer = loadImage('outfits-side/' + outfit.file);
        this.backPlayer = loadImage('outfits-back/' + outfit.file);
      }
    },
  };
  person.wear(outfits.find(o => o.file === saved.worn) ?? outfits.find(o => o.file.startsWith(defaultId)) ?? outfits[0]);
  return person;
}
const me = resident('我', 'my-wardrobe', window.myOutfits, .53, '01-');
const yao = resident('刘瑶', 'wardrobe', window.wardrobeOutfits, .43, '05-');
let active = me;
let position = active.position;
function other() { return active === me ? yao : me; }

function switchResident() {
  active = other();
  position = active.position;
  walkingTime = stride = 0;
  document.querySelector('#current').textContent = '正在控制　' + active.name;
}

const walkingBodies = new WeakMap();
const residentScale = 1.25;
function drawFootShadow(person) {
  const x = Math.round(canvas.width * person.position.x);
  const y = Math.round(canvas.height * person.position.y) - 1.5;
  const radius = (person.sideFacing ? 29 : 32) * residentScale;
  pixels.save();
  pixels.fillStyle = 'rgba(83,40,26,.165)';
  pixels.beginPath();
  pixels.ellipse(x, y, radius, 8.5, 0, 0, Math.PI * 2);
  pixels.fill();
  pixels.fillStyle = 'rgba(83,40,26,.2)';
  pixels.beginPath();
  pixels.ellipse(x, y, radius * .77, 5.5, 0, 0, Math.PI * 2);
  pixels.fill();
  pixels.restore();
}

function drawResident(person, stride) {
  const { position, facing, sideFacing, backFacing, frames, worn, player, sidePlayer, backPlayer } = person;
  const sprite = frames || (backFacing ? backPlayer : sideFacing ? sidePlayer : player);
  if (!sprite.naturalWidth) return;
  pixels.save();
  pixels.translate(Math.round(canvas.width * position.x), Math.round(canvas.height * position.y));
  pixels.scale(sideFacing && facing < 0 ? -residentScale : residentScale, residentScale);
  if (frames) {
    // The hiking frames already have soft edges, like the cream cap sprites.
    pixels.imageSmoothingEnabled = !worn.file.startsWith('04-');
    pixels.imageSmoothingQuality = 'low';
    const col = stride < .16 ? 0 : Math.round(walkingTime * 8 / Math.PI) % 16 + (stride < .72 ? 17 : 1);
    const row = backFacing ? 2 : sideFacing ? 1 : 0;
    pixels.drawImage(frames, col * 112, row * 200, 112, 200, -56, -196, 112, 200);
    pixels.restore();
    return;
  }
  const p = window.walkProfiles[worn.file.slice(0, 2)];
  const w = sprite.width, h = sprite.height;
  pixels.translate(-w / 2 + (sideFacing ? 0 : Math.sin(walkingTime) * stride * .6), -h - (sideFacing ? 0 : (1 - Math.cos(walkingTime * 2)) * stride * .2));
  if (stride < .001) {
    pixels.drawImage(sprite, 0, 0);
  } else if (p.kind === 'gown') {
    pixels.drawImage(sprite, 0, 0);
    pixels.fillStyle = '#3e271c';
    for (let leg = 0; leg < 2; leg++) {
      const cycle = Math.sin(walkingTime + leg * Math.PI);
      const lift = Math.max(0, Math.cos(walkingTime + leg * Math.PI));
      pixels.fillRect(w / 2 + (sideFacing ? cycle * 6 : leg === 0 ? -11 : 3), 175 + (sideFacing ? 0 : cycle - lift * .3) * stride, 8, 5 * stride);
    }
  } else {
    let body = walkingBodies.get(sprite);
    if (!body) {
      body = document.createElement('canvas');
      body.width = w; body.height = h;
      const ctx = body.getContext('2d');
      ctx.drawImage(sprite, 0, 0);
      ctx.clearRect(0, p.root, w, h - p.root);
      walkingBodies.set(sprite, body);
    }
    const middle = Math.floor(w / 2);
    for (let leg = 0; leg < 2; leg++) {
      const cycle = Math.sin(walkingTime + leg * Math.PI);
      const left = sideFacing ? 0 : leg === 0 ? 0 : middle - 1;
      const width = sideFacing ? w : leg === 0 ? middle + 1 : w - middle + 1;
      for (let y = p.root; y < h; y++) {
        const t = (y - p.root) / (h - p.root - 1);
        const ease = sideFacing ? t : t * t * (3 - 2 * t);
        const swing = Math.max(0, Math.cos(walkingTime + leg * Math.PI));
        const bend = Math.sin(t * Math.PI) * swing;
        const dx = sideFacing ? Math.round((cycle * ease + bend * .25) * p.travel * stride * 3.8) : 0;
        const vertical = sideFacing ? -swing * .45 : cycle * 1.45 - swing * p.lift * .46;
        const dy = vertical * ease * stride;
        const nextT = Math.min(1, t + 1 / (h - p.root - 1));
        const nextEase = sideFacing ? nextT : nextT * nextT * (3 - 2 * nextT);
        const nextDy = vertical * nextEase * stride;
        const rowHeight = Math.max(.4, 1 + nextDy - dy + .25);
        pixels.drawImage(sprite, left, y, width, 1, left + dx, y + dy, width, rowHeight);
      }
    }
    pixels.drawImage(body, 0, 0);
  }
  pixels.restore();
}

const prompt = document.querySelector('#prompt');
const dialog = document.querySelector('dialog');
const title = document.querySelector('#dialog-title');
const content = document.querySelector('#dialog-content');
const keys = new Set();
const directions = {
  ArrowUp: [0, -1], ArrowDown: [0, 1], ArrowLeft: [-1, 0], ArrowRight: [1, 0],
  w: [0, -1], s: [0, 1], a: [-1, 0], d: [1, 0],
};
const objects = {
  door: { label: '进入电竞房', x: .875, y: .515 },
  wardrobe: { label: '衣橱', x: .79, y: .52 },
  map: { label: '世界旅行地图', x: .45, y: .52 },
  gift: { label: '生日礼物', x: .675, y: .74 },
  dog: { label: '摸摸小狗', x: .43, y: .765 },
};
const obstacles = [
  [.045, .535, .23, .94], [.70, .68, .91, .91],
  [.16, .48, .32, .55],
  [.81, .54, .945, .695], [.375, .80, .475, .90],
];
const ratio = canvas.width / canvas.height;
const distance = (a, b) => Math.hypot(Math.max(0, Math.abs(a.x - b.x) - (b === objects.map ? .047 : 0)), (a.y - b.y) / ratio);

function isWalkable(x, y) {
  const marginX = .014;
  const marginY = .022;
  return x >= (inGamingRoom ? .10 : .075) && x <= (inGamingRoom ? .94 : .91) && y >= (inGamingRoom ? .63 : .515) && y <= .96 &&
    !(inGamingRoom ? gamingObstacles : obstacles).some(([left, top, right, bottom]) =>
      x + marginX > left && x - marginX < right &&
      y + marginY > top && y - marginY < bottom);
}

function canStep(x, y) {
  const parked = other().position;
  return Math.hypot((x - parked.x) * canvas.width / 80, (y - parked.y) * canvas.height / 25) >= residentScale && isWalkable(x, y);
}

function nearestObject() {
  if(distance(position,objects.door)<.095) return 'door';
  if(inGamingRoom) return;
  return Object.keys(objects)
    .filter(id => distance(position, objects[id]) < .085)
    .sort((a, b) => distance(position, objects[a]) - distance(position, objects[b]))[0];
}

function interact(id = nearestObject()) {
  if (!id || dialog.open) return;
  if(id === 'door') { changeRoom(); return; }
  keys.clear();
  title.textContent = objects[id].label;
  if (id === 'wardrobe') {
    title.textContent = '我们的衣橱';
    showWardrobe(false, active);
  } else if (id === 'map') {
    openTravel(dialog, title, content);
  } else if (id === 'gift') {
    content.innerHTML = '<p>桌上的礼物是给你的。</p><button id="unwrap">拆开礼物</button>';
    document.querySelector('#unwrap').addEventListener('click', () => {
      content.innerHTML = '<span class="gift-icon" aria-hidden="true">🎂</span><p>生日快乐！愿我们再一起去很多很多地方。</p>';
    });
  } else {
    content.innerHTML = '<div class="pet-greeting"><img src="assets/dog.png" alt="蓬松的白色小狗"><p>它摇了摇尾巴，往你手心里蹭了蹭。</p></div>';
  }
  dialog.showModal();
}

window.addEventListener('keydown', event => {
  if (dialog.open || event.altKey || event.ctrlKey || event.metaKey) return;
  const key = event.key.length === 1 ? event.key.toLowerCase() : event.key;
  if (Object.hasOwn(directions, key)) {
    event.preventDefault();
    keys.add(key);
  }
  if (key === 'e' && !event.repeat) interact();
  if (key === 'c' && !event.repeat) interact('wardrobe');
  if (key === 'Tab' && !event.shiftKey) {
    event.preventDefault();
    if (!event.repeat) switchResident();
  }
});
window.addEventListener('keyup', event => {
  keys.delete(event.key.length === 1 ? event.key.toLowerCase() : event.key);
});
window.addEventListener('blur', () => keys.clear());
document.querySelectorAll('[data-object]').forEach(button => {
  button.addEventListener('click', () => interact(button.dataset.object));
});
document.querySelectorAll('[data-key]').forEach(button => {
  button.addEventListener('pointerdown', event => {
    button.setPointerCapture(event.pointerId);
    keys.add(button.dataset.key);
  });
  for (const event of ['pointerup', 'pointercancel', 'lostpointercapture']) {
    button.addEventListener(event, () => keys.delete(button.dataset.key));
  }
});
document.querySelector('#interact').addEventListener('click', () => interact());

let previous = performance.now();
let walkingTime = 0;
let stride = 0;
canvas.addEventListener('click', event => {
  const rect = canvas.getBoundingClientRect();
  const foot = other().position;
  const dx = ((event.clientX - rect.left) / rect.width - foot.x) * canvas.width / residentScale;
  const dy = (foot.y - (event.clientY - rect.top) / rect.height) * canvas.height / residentScale;
  const height = other().frames ? 196 : other().player.naturalHeight;
  if (Math.abs(dx) < 39 && dy >= 0 && dy < height) switchResident();
});
document.querySelector('#switch').addEventListener('click', switchResident);
document.querySelector('#closet').addEventListener('click', () => interact('wardrobe'));
function tick(now) {
  const step = Math.min((now - previous) / 1000, .04) * .19;
  previous = now;
  let dx = 0;
  let dy = 0;
  for (const key of keys) {
    dx += directions[key][0];
    dy += directions[key][1];
  }
  const oldX = position.x;
  const oldY = position.y;
  const length = Math.hypot(dx, dy) || 1;
  const x = position.x + dx * step / length;
  const y = position.y + dy * step * ratio / length;
  if (canStep(x, position.y)) position.x = x;
  if (canStep(position.x, y)) position.y = y;
  const moving = oldX !== position.x || oldY !== position.y;
  if (dx) { active.facing = Math.sign(dx); active.sideFacing = true; active.backFacing = false; }
  else if (dy) { active.sideFacing = false; active.backFacing = dy < 0; }
  const seconds = step / .19;
  stride += ((moving ? 1 : 0) - stride) * Math.min(1, seconds * 12);
  if (stride < .001) { stride = 0; walkingTime = 0; }
  else walkingTime += seconds * 8;
  if (background.naturalWidth) {
    pixels.imageSmoothingEnabled = true;
    pixels.drawImage(background, 0, 0, canvas.width, canvas.height);
    pixels.imageSmoothingEnabled = false;
    drawFootShadow(me);
    drawFootShadow(yao);
    if (!inGamingRoom && dog.naturalWidth) {
      const center = Math.round(canvas.width * .425);
      const feet = Math.round(canvas.height * .91) - 3;
      pixels.save();
      pixels.fillStyle = 'rgba(83,40,26,.35)';
      pixels.beginPath();
      pixels.ellipse(center - 6, feet - 6.5, 58, 11.5, 0, 0, Math.PI * 2);
      pixels.fill();
      pixels.drawImage(dog, center - dog.width / 2, feet - dog.height);
      pixels.restore();
    }
    const behind = position.y < other().position.y;
    if (behind) drawResident(active, stride);
    drawResident(other(), 0);
    if (!behind) drawResident(active, stride);
  }
  const target = nearestObject();
  const label = target ? 'E · ' + objects[target].label : '';
  if (prompt.textContent !== label) prompt.textContent = label;
  requestAnimationFrame(tick);
}
requestAnimationFrame(tick);

function showWardrobe(managing, owner) {
  const { outfits, hidden, worn } = owner;
  content.replaceChildren();
  const toolbar = document.createElement('div');
  toolbar.className = 'wardrobe-toolbar';
  const grid = document.createElement('div');
  grid.className = owner === me ? 'wardrobe-grid personal' : 'wardrobe-grid';
  content.append(toolbar, grid);
  const selected = new Set();
  const addButton = (label, action) => {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = label;
    button.addEventListener('click', action);
    toolbar.append(button);
    return button;
  };
  for (const person of [me, yao]) {
    const tab = addButton(person.name + '的衣橱', () => showWardrobe(false, person));
    tab.setAttribute('aria-pressed', String(person === owner));
  }
  addButton(managing ? '返回换装' : '批量管理', () => showWardrobe(!managing, owner));
  if (managing) {
    const changeVisibility = shouldHide => {
      for (const file of selected) {
        if (shouldHide) hidden.add(file);
        else hidden.delete(file);
      }
      owner.save();
      showWardrobe(true, owner);
    };
    addButton('全选', () => {
      grid.querySelectorAll('input').forEach(input => { input.checked = true; });
      outfits.forEach(({ file }) => selected.add(file));
    });
    addButton('隐藏所选', () => changeVisibility(true));
    addButton('恢复所选', () => changeVisibility(false));
  }
  const available = outfits.filter(({ file }) => managing || !hidden.has(file));
  if (!available.length) grid.textContent = '衣橱里没有可选装扮。可在批量管理里恢复。';
  for (const outfit of available) {
    const card = document.createElement(managing ? 'label' : 'button');
    card.className = 'outfit-card';
    const preview = owner === me ? document.createElement('canvas') : loadImage('outfits/' + outfit.file);
    if (owner === me) {
      const frames = loadImage('mine/' + outfit.file);
      preview.width = 112; preview.height = 200;
      frames.onload = () => preview.getContext('2d').drawImage(frames, 0, 0);
    } else {
      preview.alt = '';
    }
    const label = document.createElement('span');
    label.textContent = outfit.name + (hidden.has(outfit.file) ? ' · 已隐藏' : worn === outfit ? ' · 穿着中' : '');
    card.append(preview, label);
    if (managing) {
      const checkbox = document.createElement('input');
      checkbox.type = 'checkbox';
      checkbox.setAttribute('aria-label', outfit.name);
      checkbox.addEventListener('change', () => {
        if (checkbox.checked) selected.add(outfit.file);
        else selected.delete(outfit.file);
      });
      card.prepend(checkbox);
    } else {
      card.setAttribute('aria-pressed', String(worn === outfit));
      card.addEventListener('click', () => {
        owner.wear(outfit);
        owner.save();
        showWardrobe(false, owner);
      });
    }
    grid.append(card);
  }
}

const gamingObstacles = [
  [.225,.37,.805,.62],[.315,.46,.415,.72],[.61,.46,.715,.72],
  [.06,.36,.23,.76],[.82,.41,.99,.86],[.425,.685,.605,.93],
];
const doorButton=document.createElement('button');
doorButton.type='button';doorButton.className='hotspot';
doorButton.addEventListener('click',changeRoom);room.append(doorButton);
function layoutDoor() {
  Object.assign(doorButton.style,inGamingRoom ? {left:'1%',top:'40%',width:'9%',height:'56%'} : {left:'89%',top:'13%',width:'10.5%',height:'43%'});
  doorButton.setAttribute('aria-label',objects.door.label);
}
function changeRoom() {
  inGamingRoom=!inGamingRoom;
  background=inGamingRoom ? gamingBackground : livingBackground;
  Object.assign(position,inGamingRoom ? {x:.14,y:.82} : {x:.875,y:.515});
  objects.door=inGamingRoom ? {label:'返回客厅',x:.14,y:.82} : {label:'进入电竞房',x:.875,y:.515};
  Object.assign(other().position, inGamingRoom ? { x:.25, y:.82 } : { x:.76, y:.52 });
  keys.clear(); walkingTime = stride = 0;
  me.sideFacing = me.backFacing = yao.sideFacing = yao.backFacing = false;
  document.querySelector('h1').textContent=inGamingRoom ? '我们的电竞房' : '我们的小屋';
  document.querySelectorAll('[data-object]').forEach(button=>{button.hidden=inGamingRoom;});
  layoutDoor();
}
layoutDoor();
