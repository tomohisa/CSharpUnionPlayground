export const byId = id => document.getElementById(id);
export const seatName = seat => seat === 0 ? 'あなた' : `CPU ${seat}`;

export function tag(name, text, className = '') {
  const element = document.createElement(name);
  element.className = className;
  element.textContent = text;
  return element;
}

export function cardFace(card, selectable = false) {
  const face = tag(selectable ? 'button' : 'div', '', card.red ? 'card red' : 'card');
  if (selectable) face.type = 'button';
  face.setAttribute('aria-label', card.label);
  face.append(tag('span', card.suitGlyph), tag('b', card.rankLabel));
  return face;
}

export function renderOpponents(container, counts, current) {
  container.replaceChildren();
  for (const [seat, count] of counts.entries()) {
    if (seat === 0) continue;
    const panel = tag('div', '', 'seat');
    panel.classList.toggle('active', seat === current);
    panel.append(tag('strong', seatName(seat)), tag('small', count ? `手札 ${count}枚` : '手札なし'));
    container.append(panel);
  }
}
