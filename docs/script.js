'use strict';

const $ = (selector, root = document) => root.querySelector(selector);
const calm = matchMedia('(prefers-reduced-motion: reduce)');
const wait = ms => new Promise(resolve => setTimeout(resolve, calm.matches ? 0 : ms));

/* The click ring of the app, anywhere on the page. */
addEventListener('pointerdown', event => {
  if (calm.matches || event.button !== 0) return;
  const ring = document.createElement('span');
  ring.className = 'klikring';
  ring.style.left = `${event.clientX}px`;
  ring.style.top = `${event.clientY}px`;
  ring.addEventListener('animationend', () => ring.remove());
  document.body.append(ring);
});

/* The pointer in the hero leans towards the mouse. */
$('.hero').addEventListener('pointermove', event => {
  if (calm.matches) return;
  const box = $('.ring').getBoundingClientRect();
  const x = event.clientX - box.left - box.width / 2;
  const y = event.clientY - box.top - box.height / 2;
  const length = Math.hypot(x, y) || 1;
  const step = Math.min(12, length / 12);
  $('.pijl').style.transform = `translate(${x / length * step}px, ${y / length * step}px)`;
});

/* ---------- The portal to practise in ---------- */
const portal = $('#portaal');
const content = $('#pinhoud');
const form = { datum: '', soort: '' };

const pages = {
  start: () => `
    <div class="pkop"><h4>Welkom, Sanne</h4></div>
    <div class="pvakken">
      <button type="button" class="pvak" data-ga="verlof" data-naam="Verlof regelen">Verlof regelen<b>96 uur over</b></button>
      <button type="button" class="pvak" data-ga="declaraties" data-naam="Declaraties bekijken">Declaraties bekijken<b>2 open</b></button>
      <button type="button" class="pvak" data-naam="Loonstrook">Loonstrook<b>December</b></button>
    </div>`,
  verlof: () => `
    <div class="pkop"><h4>Mijn verlof</h4><button type="button" class="pknop" data-ga="aanvraag" data-naam="Verlof aanvragen">Verlof aanvragen</button></div>
    <div class="pvakken">
      <div class="pvak">Beschikbaar<b>96 uur</b></div><div class="pvak">Ingepland<b>24 uur</b></div><div class="pvak">Opgenomen<b>72 uur</b></div>
    </div>
    <div class="prij"><span>8 t/m 10 februari</span><span>Goedgekeurd</span></div>
    <div class="prij"><span>19 t/m 22 oktober</span><span>Opgenomen</span></div>`,
  aanvraag: () => `
    <div class="pkop"><h4>Verlof aanvragen</h4></div>
    <div class="pform">
      <div><span>Begindatum</span><button type="button" class="pveld ${form.datum && 'vol'}" data-vul="datum" data-naam="Begindatum" data-soort="veld">${form.datum || 'Kies een datum'}</button></div>
      <div><span>Soort verlof</span><button type="button" class="pveld ${form.soort && 'vol'}" data-vul="soort" data-naam="Soort verlof" data-soort="keuzelijst">${form.soort || 'Kies een soort'}</button></div>
    </div>
    <button type="button" class="pknop" data-ga="klaar" data-naam="Versturen">Versturen</button>`,
  klaar: () => `
    <div class="pkop"><h4>Je aanvraag is verstuurd</h4></div>
    <p style="margin-bottom:20px">Je leidinggevende krijgt een bericht.</p>
    <button type="button" class="pknop" data-ga="verlof" data-naam="Terug naar mijn verlof">Terug naar mijn verlof</button>`,
  declaraties: () => `
    <div class="pkop"><h4>Declaraties</h4><button type="button" class="pknop" data-naam="Nieuwe declaratie">Nieuwe declaratie</button></div>
    <div class="prij"><span>Reiskosten november</span><span>In behandeling</span></div>
    <div class="prij"><span>Beeldscherm</span><span>In behandeling</span></div>`,
};

function show(page) {
  content.innerHTML = pages[page]();
  portal.querySelectorAll('.pnav button').forEach(button =>
    button.classList.toggle('aan', button.dataset.ga === page || (button.dataset.ga === 'verlof' && ['aanvraag', 'klaar'].includes(page))));
}

/* ---------- Recording ---------- */
const frame = $('#venster');
const curtain = $('#gordijn');
const bar = $('#balk');
const tip = $('#tip');
const maximum = 12;
let steps = [];
let state = 'rust';

const kinds = { veld: name => `Klik in het veld "${name}"`, keuzelijst: name => `Klik op de keuzelijst "${name}"` };
const titleOf = target => target ? (kinds[target.dataset.soort] ?? (name => `Klik op "${name}"`))(target.dataset.naam) : 'Klik op de gemarkeerde plek';

/* Like the app: the picture is taken before the click changes the page. */
function capture(event) {
  if (state !== 'opname' || steps.length >= maximum) return;
  const target = event.target.closest('[data-naam]');
  const box = portal.getBoundingClientRect();
  const area = target?.getBoundingClientRect();
  const picture = portal.cloneNode(true);
  picture.removeAttribute('id');
  picture.querySelectorAll('[id]').forEach(element => element.removeAttribute('id'));
  // Enter and the space bar also click, but have no position of their own.
  const point = event.detail === 0 && area
    ? { x: area.left + area.width / 2 - box.left, y: area.top + area.height / 2 - box.top }
    : { x: event.clientX - box.left, y: event.clientY - box.top };
  steps.push({
    title: titleOf(target), picture, point, width: box.width, height: box.height,
    area: area && { x: area.left - box.left, y: area.top - box.top, width: area.width, height: area.height },
  });
  updateBar(true);
}

portal.addEventListener('click', event => {
  capture(event);
  const target = event.target.closest('[data-naam]');
  if (!target) return;
  const { vul, ga } = target.dataset;
  if (vul) {
    form[vul] = vul === 'datum' ? 'Maandag 12 januari' : 'Vakantie';
    show('aanvraag');
    $(`[data-vul="${vul}"]`, content).focus({ preventScroll: true });
  } else if (ga) {
    const hadFocus = content.contains(document.activeElement);
    show(ga);
    if (hadFocus) $('button', content)?.focus({ preventScroll: true });
  }
});

function drawLine(isNew) {
  const shown = Math.min(3, steps.length);
  const last = 14 + 52 * Math.max(0, shown - 1);
  let svg = shown ? `<path d="M${steps.length > 3 ? -20 : 14} 20H${last}"/>` : '';
  svg += `<path class="volgt" d="M${shown ? last : 14} 20H170"/>`;
  for (let i = 0; i < shown; i++) {
    svg += i === shown - 1 ? `<circle class="nieuw" cx="${14 + 52 * i + 2}" cy="20" r="12"/>` : `<circle cx="${14 + 52 * i}" cy="20" r="8"/>`;
  }
  $('#balk-lijn').innerHTML = `<g>${svg}</g>`;
  if (isNew && !calm.matches) {
    const group = $('#balk-lijn g');
    group.style.transition = 'none';
    group.style.transform = 'translateX(52px)';
    group.getBoundingClientRect();
    group.style.transition = '';
    group.style.transform = '';
  }
}

function updateBar(isNew = false) {
  const paused = state === 'pauze';
  const count = steps.length;
  bar.classList.toggle('gepauzeerd', paused);
  $('#balk-titel').textContent = paused ? 'Gepauzeerd' : count ? `Stap ${count}` : 'Opname loopt';
  $('#balk-sub').textContent = paused ? 'Klikken tellen niet mee' : count ? 'vastgelegd' : 'Klik in het portaal';
  $('#terug').disabled = !count;
  $('#stop').disabled = !count;
  $('#pauze').setAttribute('aria-pressed', paused);
  $('#pauze').setAttribute('aria-label', paused ? 'Verder opnemen' : 'Pauze');
  $('#pauze').title = paused ? 'Verder opnemen' : 'Pauze';
  $('#pauze path').setAttribute('d', paused ? 'M6 4L16 10L6 16Z' : 'M5 4h4v12H5zM11 4h4v12h-4z');
  tip.hidden = paused || (count > 0 && count < maximum);
  tip.textContent = count >= maximum
    ? 'Voor dit voorbeeld is twaalf stappen genoeg. Klik op Stoppen.'
    : 'Tip: ga naar Verlof, kies Verlof aanvragen, vul de velden in en klik op Versturen.';
  drawLine(isNew);
}

async function start() {
  state = 'aftellen';
  steps = [];
  form.datum = form.soort = '';
  $('#resultaat').hidden = true;
  show('start');
  portal.inert = true;
  curtain.hidden = false;
  for (const number of [3, 2, 1]) {
    curtain.innerHTML = `<span class="tel" role="status">${number}</span>`;
    await wait(650);
  }
  curtain.hidden = true;
  portal.inert = false;
  frame.classList.add('opname');
  state = 'opname';
  bar.hidden = false;
  updateBar();
  $('.pnav button', portal).focus({ preventScroll: true });
}

function stop() {
  state = 'klaar';
  portal.inert = true;
  frame.classList.remove('opname');
  bar.hidden = tip.hidden = true;
  curtain.innerHTML = '<button type="button" class="knop hoofd groot"><i class="stip" aria-hidden="true"></i>Opnieuw opnemen</button>';
  curtain.hidden = false;
  buildPlan();
  const result = $('#resultaat');
  result.hidden = false;
  fitPictures();
  result.scrollIntoView({ block: 'start', behavior: calm.matches ? 'auto' : 'smooth' });
  result.focus({ preventScroll: true });
}

/* ---------- The finished guide ---------- */
const plan = $('#plan');

function buildPlan() {
  $('#resultaat-titel').textContent = steps.length === 1 ? 'Je stappenplan met 1 stap staat klaar' : `Je stappenplan met ${steps.length} stappen staat klaar`;
  plan.replaceChildren(...steps.map((step, index) => {
    const item = document.createElement('li');
    item.style.setProperty('--i', Math.min(index, 6));
    const number = Object.assign(document.createElement('span'), { className: 'nr', textContent: index + 1 });
    const title = Object.assign(document.createElement('input'), { value: step.title });
    title.setAttribute('aria-label', `Titel van stap ${index + 1}`);
    const view = Object.assign(document.createElement('div'), { className: 'beeld' });
    view.setAttribute('role', 'img');
    view.setAttribute('aria-label', `Screenshot bij stap ${index + 1}`);
    const layer = Object.assign(document.createElement('div'), { className: 'schaal' });
    layer.style.width = `${step.width}px`;
    layer.style.height = `${step.height}px`;
    step.picture.inert = true;
    step.mark = document.createElement('div');
    step.view = view;
    step.layer = layer;
    layer.append(step.picture, step.mark);
    view.append(layer);
    item.append(number, title, view);
    return item;
  }));
  placeMarks();
}

function placeMarks() {
  const shape = $('input[name=vorm]:checked').value;
  steps.forEach((step, index) => {
    // Without a known element, the frame falls back to a ring, just like in the app.
    const kind = shape === 'kader' && !step.area ? 'ring' : shape;
    const mark = step.mark;
    mark.className = `merk ${kind}`;
    mark.textContent = kind === 'nummer' ? index + 1 : '';
    let { x, y } = step.point;
    let width = kind === 'nummer' ? 40 : 62;
    let height = width;
    if (kind === 'kader') {
      const space = 11;
      ({ x, y, width, height } = { x: step.area.x - space, y: step.area.y - space, width: step.area.width + 2 * space, height: step.area.height + 2 * space });
      // At the edge of the picture, the line and its white border stay visible.
      const top = Math.max(3, y);
      height -= top - y;
      y = top;
    } else {
      x -= width / 2;
      y -= height / 2;
    }
    Object.assign(mark.style, { left: `${x}px`, top: `${y}px`, width: `${width}px`, height: `${height}px` });
  });
}

function fitPictures() {
  const zoomed = $('#zoom').checked;
  for (const step of steps) {
    if (!step.view?.isConnected) continue;
    const scale = step.view.clientWidth / step.width;
    step.view.style.height = `${step.height * scale}px`;
    const factor = scale * (zoomed ? 1.9 : 1);
    const clamp = (centre, size) => Math.min(0, Math.max(size * scale - size * factor, size * scale / 2 - centre * factor));
    step.layer.style.transform = `translate(${clamp(step.point.x, step.width)}px, ${clamp(step.point.y, step.height)}px) scale(${factor})`;
  }
}

curtain.addEventListener('click', event => { if (event.target.closest('button')) start(); });
$('#opnieuw').addEventListener('click', () => {
  $('#proberen').scrollIntoView({ behavior: calm.matches ? 'auto' : 'smooth' });
  start();
});
$('#stop').addEventListener('click', stop);
$('#pauze').addEventListener('click', () => { state = state === 'pauze' ? 'opname' : 'pauze'; updateBar(); });
$('#terug').addEventListener('click', () => {
  steps.pop();
  updateBar();
  if (!steps.length) $('#pauze').focus();
});
document.querySelectorAll('input[name=vorm]').forEach(input => input.addEventListener('change', placeMarks));
$('#zoom').addEventListener('change', fitPictures);
addEventListener('resize', fitPictures);
portal.inert = true;
show('start');

/* ---------- The line that follows the reader ---------- */
const line = $('#lijn');
const stops = [...line.querySelectorAll('.stap')];
let planned = false;

function followLine() {
  planned = false;
  const box = line.getBoundingClientRect();
  const reader = innerHeight * .62;
  $('#lijn-vol').style.transform = `scaleY(${Math.min(1, Math.max(0, (reader - box.top - 20) / (box.height - 20)))})`;
  let current = -1;
  stops.forEach((stop, index) => { if (stop.getBoundingClientRect().top + 20 <= reader) current = index; });
  stops.forEach((stop, index) => {
    stop.classList.toggle('aan', index === current);
    stop.classList.toggle('geweest', index < current);
  });
}
const planLine = () => { if (!planned) { planned = true; requestAnimationFrame(followLine); } };
addEventListener('scroll', planLine, { passive: true });
addEventListener('resize', planLine);
followLine();

/* ---------- Blur in the pixels ---------- */
const canvas = $('#blur');
const pen = canvas.getContext('2d', { willReadFrequently: true });
const clear = $('#blur-leeg');
let before = null;
let from = null;

function drawCard() {
  const font = (weight, size) => { pen.font = `${weight} ${size}px Atkinson, "Segoe UI", sans-serif`; };
  pen.fillStyle = '#fff'; pen.fillRect(0, 0, 840, 480);
  pen.fillStyle = '#1E4E8C'; pen.fillRect(0, 0, 840, 76);
  pen.fillStyle = '#fff'; font(700, 30); pen.fillText('Personeelskaart', 36, 49);
  pen.fillStyle = '#C9BED1'; pen.beginPath(); pen.arc(132, 208, 66, 0, 7); pen.fill();
  pen.fillStyle = '#fff'; pen.beginPath(); pen.arc(132, 190, 25, 0, 7); pen.fill();
  pen.beginPath(); pen.arc(132, 262, 44, Math.PI, 0); pen.fill();
  pen.fillStyle = '#1F2933'; font(700, 46); pen.fillText('Sanne de Wit', 236, 200);
  font(400, 28); pen.fillStyle = '#52606D'; pen.fillText('Afdeling Verkoop', 236, 246);
  [['Personeelsnummer', '30418'], ['Adres', 'Stationsweg 12, Voorbeeldstad']].forEach(([label, value], i) => {
    const y = 344 + i * 66;
    pen.fillStyle = '#D5DBE3'; pen.fillRect(36, y - 42, 768, 2);
    pen.fillStyle = '#52606D'; font(400, 26); pen.fillText(label, 36, y);
    pen.fillStyle = '#1F2933'; font(600, 26); pen.fillText(value, 336, y);
  });
  before = null;
  clear.disabled = true;
}

/* Replaces the area by the average colour of blocks. The original pixels are gone. */
function blur(x1, y1, x2, y2) {
  const x = Math.max(0, Math.round(Math.min(x1, x2)));
  const y = Math.max(0, Math.round(Math.min(y1, y2)));
  const width = Math.min(840, Math.round(Math.max(x1, x2))) - x;
  const height = Math.min(480, Math.round(Math.max(y1, y2))) - y;
  if (width < 8 || height < 8) return;
  const block = Math.max(20, Math.floor(Math.min(width, height) / 3));
  for (let top = y; top < y + height; top += block) {
    for (let left = x; left < x + width; left += block) {
      const w = Math.min(block, x + width - left);
      const h = Math.min(block, y + height - top);
      const { data } = pen.getImageData(left, top, w, h);
      const sum = [0, 0, 0];
      for (let i = 0; i < data.length; i += 4) { sum[0] += data[i]; sum[1] += data[i + 1]; sum[2] += data[i + 2]; }
      pen.fillStyle = `rgb(${sum.map(v => Math.round(v / (w * h))).join(' ')})`;
      pen.fillRect(left, top, w, h);
    }
  }
  clear.disabled = false;
}

const place = event => {
  const box = canvas.getBoundingClientRect();
  return [(event.clientX - box.left) / box.width * 840, (event.clientY - box.top) / box.height * 480];
};
canvas.addEventListener('pointerdown', event => {
  if (event.button !== 0) return;
  from = place(event);
  before = pen.getImageData(0, 0, 840, 480);
  canvas.setPointerCapture(event.pointerId);
});
canvas.addEventListener('pointermove', event => {
  if (!from) return;
  const to = place(event);
  pen.putImageData(before, 0, 0);
  blur(...from, ...to);
  pen.strokeStyle = '#D3145A';
  pen.lineWidth = 4;
  pen.strokeRect(from[0], from[1], to[0] - from[0], to[1] - from[1]);
});
const finish = event => {
  if (!from) return;
  pen.putImageData(before, 0, 0);
  if (event.type === 'pointerup') blur(...from, ...place(event));
  from = null;
};
canvas.addEventListener('pointerup', finish);
canvas.addEventListener('pointercancel', finish);
$('#blur-naam').addEventListener('click', () => blur(228, 154, 530, 216));
clear.addEventListener('click', () => { drawCard(); $('#blur-naam').focus(); });
Promise.all([400, 600, 700].map(weight => document.fonts.load(`${weight} 20px Atkinson`))).then(drawCard, drawCard);

/* ---------- Formats ---------- */
const formats = {
  pdf: ['.pdf', 'Een PDF met genummerde stappen, klaar om te delen of te printen.'],
  word: ['.docx', 'Een Word-document waarin je de tekst verder kunt bewerken.'],
  html: ['.html', 'Eén bestand voor de browser, met alle afbeeldingen erin.'],
  png: ['.png', 'Een map met alleen de afbeeldingen.'],
};
document.querySelectorAll('input[name=formaat]').forEach(input => input.addEventListener('change', () => {
  const [extension, text] = formats[input.value];
  const sheet = $('#blad');
  sheet.dataset.formaat = input.value;
  $('#ext').textContent = extension;
  $('#formaat-tekst').textContent = text;
  sheet.classList.remove('wissel');
  sheet.getBoundingClientRect();
  sheet.classList.add('wissel');
}));
