import { byId, seatName, tag, cardFace, renderOpponents } from './ui.js';

const status = byId('status');
const detail = byId('detail');
const choices = byId('choices');
const hand = byId('hand');
const move = byId('move');
const start = byId('new-game');
const cpu = byId('cpu-step');
const stage = byId('move-stage');
const sourceCards = byId('from-cards');
const targetCards = byId('to-cards');
const discard = byId('discard-pile');
const discardCount = byId('discard-count');
const motionPreference = matchMedia('(prefers-reduced-motion: reduce)');
let game;
let busy = false;

function hideStage() {
  stage.hidden = true;
  discard.replaceChildren();
}

function render() {
  choices.replaceChildren();
  hand.replaceChildren();
  start.disabled = busy;
  cpu.hidden = true;
  cpu.disabled = busy;
  byId('hand-count').textContent = game?.counts.length ? `${game.yourHand.length}枚` : '';
  renderOpponents(byId('opponents'), game?.counts ?? [], game?.currentSeat);

  if (!game) {
    status.textContent = '対戦の準備';
    detail.textContent = 'CPU 3人と、ジョーカー1枚のババ抜き。';
  } else if (game.loserSeat !== null) {
    status.textContent = game.loserSeat === 0 ? 'あなたの負け' : 'あなたの勝ち';
    detail.textContent = `ジョーカーが残ったのは ${seatName(game.loserSeat)}。`;
  } else {
    hand.append(...game.yourHand.map(card => cardFace(card)));
    status.textContent = `${seatName(game.currentSeat)} の手番`;
    if (game.currentSeat === 0) {
      detail.textContent = `${seatName(game.sourceSeat)} の裏向きの札から1枚選んでください。`;
      for (let position = 1; position <= game.counts[game.sourceSeat]; position++) {
        const button = tag('button', position, 'card back');
        button.type = 'button';
        button.disabled = busy;
        button.setAttribute('aria-label', `${position}番の札を引く`);
        button.onclick = () => draw(position);
        choices.append(button);
      }
    } else {
      detail.textContent = `${seatName(game.sourceSeat)} の札を引きます。`;
      cpu.hidden = false;
    }
  }
}

async function animate(element, keyframes, duration) {
  if (motionPreference.matches) return;
  await element.animate(keyframes, { duration, easing: 'ease-in-out' }).finished;
}

async function transfer(element, destination, duration, shrink = false) {
  const from = element.getBoundingClientRect();
  const marker = tag('div', '', 'card slot-marker');
  destination.append(marker);
  const to = marker.getBoundingClientRect();
  await animate(element, [
    { transform: 'translate(0, 0)', opacity: 1 },
    { transform: `translate(${to.left - from.left}px, ${to.top - from.top}px) scale(${shrink ? .8 : 1})`, opacity: 1 }
  ], duration);
  marker.replaceWith(element);
}

async function showMove(result) {
  const turn = result.lastMove;
  stage.hidden = false;
  byId('from-label').textContent = `${seatName(turn.source)} の手札`;
  byId('to-label').textContent = `${seatName(turn.actor)} が引く`;
  sourceCards.replaceChildren();
  targetCards.replaceChildren();
  discardCount.textContent = `${result.discardedCount - turn.pair.length}枚`;
  for (let i = 1; i <= turn.sourceCount; i++)
    sourceCards.append(tag('span', i, i === turn.position ? 'mini-back picked' : 'mini-back'));

  move.textContent = `${seatName(turn.actor)} が ${seatName(turn.source)} の ${turn.position} 番の札を引く。`;
  const selected = sourceCards.children[turn.position - 1];
  const traveling = tag('div', '◆', 'card back traveling');
  selected.replaceWith(traveling);
  await transfer(traveling, targetCards, 620);

  if (turn.drawn) {
    await animate(traveling, [{ transform: 'rotateY(0)' }, { transform: 'rotateY(90deg)' }], 160);
    const face = cardFace(turn.drawn);
    traveling.replaceWith(face);
    await animate(face, [{ transform: 'rotateY(90deg)' }, { transform: 'rotateY(0)' }], 190);
  }

  if (!turn.pair.length) {
    move.textContent += ' ペアはできず、手札に加えた。';
    return;
  }

  const pair = turn.pair.map(card => cardFace(card));
  targetCards.replaceChildren(...pair);
  move.textContent = `${seatName(turn.actor)} が ${turn.pair.map(card => card.label).join(' と ')} のペアを作った。`;
  await animate(targetCards, [{ opacity: .5 }, { opacity: 1 }, { opacity: 1 }], 850);
  discard.replaceChildren();
  await Promise.all(pair.map(card => transfer(card, discard, 680, true)));
  discardCount.textContent = `${result.discardedCount}枚`;
  move.textContent += ' 2枚を捨て札の山へ。';
}

async function playRequest(path, body) {
  if (busy) return;
  busy = true;
  render();
  try {
    const response = await fetch(path, {
      method: 'POST',
      ...(body ? {headers: {'Content-Type': 'application/json'}, body: JSON.stringify(body)} : {})
    });
    if (response.status === 404) {
      game = undefined;
      hideStage();
      throw Error('ゲームの有効期限が切れました。新しいゲームを始めてください。');
    }
    if (!response.ok && response.status !== 409) throw Error('操作できませんでした。もう一度お試しください。');
    const result = await response.json();
    if (body && response.ok && result.lastMove) await showMove(result);
    else if (!body) {
      hideStage();
      move.textContent = `配札時に ${result.discardedCount} 枚をペアにして捨てました。`;
    }
    game = result;
  } catch (failure) {
    move.textContent = failure.message;
  } finally {
    busy = false;
    render();
  }
}

function draw(position) {
  return playRequest('/api/game/turn', { revision: game.revision, position });
}

cpu.onclick = () => draw(null);
start.onclick = () => playRequest('/api/game');
fetch('/api/game').then(async response => {
  if (response.ok && !game && !busy) game = await response.json();
}).catch(() => {}).finally(render);
