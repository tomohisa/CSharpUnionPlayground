import { byId, seatName, tag, cardFace, renderOpponents } from './ui.js';

const human = 0;
const status = byId('status');
const detail = byId('detail');
const hand = byId('hand');
const move = byId('move');
const start = byId('new-game');
const cpu = byId('cpu-step');
const pass = byId('pass');
const suggest = byId('suggest');
const selected = new Set();
const classes = ['大富豪', '富豪', '貧民', '大貧民'];
let game;
let busy = false;

function isMatch(play) {
  return play.slots.length === selected.size && play.slots.every(slot => selected.has(slot));
}

function renderChoices() {
  const container = byId('play-choices');
  container.replaceChildren();
  for (const play of game.plays.filter(isMatch)) {
    const button = tag('button', `${play.label}を出す${play.foulFinish ? '（反則上がり）' : ''}`, 'action');
    button.type = 'button';
    button.disabled = busy;
    button.onclick = () => sendTurn('play', play.slots, play.asRun);
    container.append(button);
  }
  if (!container.childElementCount)
    container.append(tag('span', selected.size ? 'この組み合わせは出せません。' : '手札を選んで出してください。'));
}

function render() {
  const running = game && !game.places.length;
  const yourTurn = running && game.currentSeat === human;
  start.hidden = Boolean(running);
  start.disabled = busy;
  start.textContent = game?.places.length ? '次の対戦へ' : '新しいゲーム';
  cpu.hidden = !running || yourTurn;
  cpu.disabled = busy;
  byId('hand-section').hidden = !running;
  byId('move-actions').hidden = !yourTurn;
  byId('round-info').textContent = game ? `第 ${game.roundNumber} 戦` : '';
  renderOpponents(byId('opponents'), game?.counts ?? [], game?.currentSeat);
  hand.replaceChildren();
  const table = byId('table-cards');
  const last = byId('last-play');
  const ranking = byId('ranking');
  table.replaceChildren();
  last.replaceChildren();
  ranking.replaceChildren();
  ranking.hidden = true;
  move.textContent = '';

  if (!game) {
    status.textContent = '対戦の準備';
    detail.textContent = '同じ枚数・組み合わせで、場より強い手を出します。';
    return;
  }

  if (game.lastMove) {
    const event = game.lastMove;
    const exit = event.exit === 'Foul' ? ' 反則上がり。' : event.exit === 'WentOut' ? ' 上がり。' : '';
    const downfall = event.downfall === null ? '' : ` ${seatName(event.downfall)} は都落ち。`;
    move.textContent = `${seatName(event.seat)} が${event.cards.length ? event.run ? '階段を出した。' : '札を出した。' : 'パスした。'}${event.cleared ? ' 場が流れた。' : ''}${exit}${downfall}`;
    if (event.cleared || !running) last.append(...event.cards.map(card => cardFace(card)));
  }

  if (!running) {
    status.textContent = '順位が確定しました';
    detail.textContent = '次の対戦では、今回の順位で札を交換します。';
    ranking.hidden = false;
    for (const [i, place] of game.places.entries()) {
      const reason = {Foul:'（反則上がり）', Downfall:'（都落ち）'}[place.reason] ?? '';
      ranking.append(tag('li', `${classes[i]}　${seatName(place.seat)}${reason}`));
    }
    return;
  }

  status.textContent = `${seatName(game.currentSeat)} の手番`;
  const locked = ['♣','♦','♥','♠'].filter((_, i) => game.lockedSuits & (1 << i)).join('');
  detail.textContent = [game.reversed ? '革命中：2が弱く、3が強い' : '通常：3が弱く、2が強い',
    locked ? `縛り ${locked}` : '', game.table.length ? '' : '場は空'].filter(Boolean).join(' ｜ ');
  table.append(...game.table.map(card => cardFace(card)));
  byId('hand-count').textContent = `${game.yourHand.length}枚`;
  for (const [slot, card] of game.yourHand.entries()) {
    const face = cardFace(card, yourTurn);
    if (yourTurn) {
      face.disabled = busy;
      face.setAttribute('aria-pressed', String(selected.has(slot)));
      face.onclick = () => {
        if (selected.has(slot)) selected.delete(slot);
        else selected.add(slot);
        face.setAttribute('aria-pressed', String(selected.has(slot)));
        renderChoices();
      };
    }
    hand.append(face);
  }
  pass.disabled = busy || !game.canPass;
  suggest.disabled = busy || !game.plays.length;
  if (yourTurn) renderChoices();
}

async function request(path, body) {
  if (busy) return;
  busy = true;
  render();
  let error;
  try {
    const response = await fetch(path, {
      method:'POST',
      ...(body ? {headers:{'Content-Type':'application/json'}, body:JSON.stringify(body)} : {})
    });
    if (response.status === 404) {
      game = undefined;
      throw Error('ゲームの有効期限が切れました。');
    }
    if (!response.ok && response.status !== 409)
      throw Error(await response.json().catch(() => '操作できませんでした。'));
    game = await response.json();
    selected.clear();
  } catch (failure) {
    error = failure.message;
  } finally {
    busy = false;
    render();
    if (error) move.textContent = error;
  }
}

function sendTurn(action, slots = [], asRun = false) {
  return request('/api/daifugo/turn', { revision:game.revision, action, slots, asRun });
}

start.onclick = () => request('/api/daifugo');
cpu.onclick = () => sendTurn('cpu');
pass.onclick = () => sendTurn('pass');
suggest.onclick = () => {
  const option = game.plays.find(play => !play.foulFinish) ?? game.plays[0];
  if (!option) return;
  selected.clear();
  for (const slot of option.slots) selected.add(slot);
  render();
};

fetch('/api/daifugo').then(async response => {
  if (response.ok && !game && !busy) game = await response.json();
}).catch(() => {}).finally(render);
