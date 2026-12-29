// Injected into each browser evaluation. Never pick an arbitrary player on a tie.
function petPrimary(rows) {
  if (rows.length < 2) return null;
  const parts = rows.map(row => {
    const video = row.video || row.element;
    const player = video.closest('[data-e2e="player-container"]');
    const card = video.closest('[data-e2e="feed-active-video"],[data-e2e="video-detail"]');
    const rect = video.getBoundingClientRect();
    let left = Math.max(0, rect.left), top = Math.max(0, rect.top);
    let right = Math.min(innerWidth, rect.right), bottom = Math.min(innerHeight, rect.bottom);
    if (video.closest('[inert],[aria-hidden="true"]')) return null;
    for (let node = video.parentElement; node; node = node.parentElement) {
      const css = getComputedStyle(node);
      if (css.visibility === 'hidden' || css.display === 'none' || Number(css.opacity) === 0) return null;
      if (css.overflowX === 'visible' && css.overflowY === 'visible') continue;
      const box = node.getBoundingClientRect();
      if (css.overflowX !== 'visible') { left = Math.max(left, box.left); right = Math.min(right, box.right); }
      if (css.overflowY !== 'visible') { top = Math.max(top, box.top); bottom = Math.min(bottom, box.bottom); }
    }
    const width = right - left, height = bottom - top;
    if (width < 2 || height < 2) return null;
    const playing = !video.paused && !video.ended && video.readyState >= 2;
    const owner = player || card;
    let hits = 0;
    for (const [dx,dy] of [[.5,.5],[.35,.38],[.65,.62]]) {
      const stack = document.elementsFromPoint(left + dx*width, top + dy*height);
      const node = stack[0];
      if (!node || node.closest('[data-e2e="im-dialog"],[data-e2e="conversation-item"],#captcha_container')) continue;
      const first = stack.find(x => x.tagName === 'VIDEO');
      if (first && first !== video) continue;
      if (node === video || (owner?.contains(node) && (first === video || owner.querySelectorAll('video').length === 1))) hits++;
    }
    return { row, card, owner, playing, video, hits, area: width * height, width, height };
  }).filter(Boolean);
  const clear = parts.filter(p => p.hits >= 2 && p.owner && p.video.readyState >= 2 &&
    p.width >= 120 && p.height >= 120 && p.area >= innerWidth * innerHeight * .075);
  const winners = clear.filter(p => parts.every(q => {
    if (q === p) return true;
    if (q.playing && q.area >= p.area * .25) return false;
    if (q.area < p.area * .25) return true;
    if (q.hits) return false;
    // A second large layer can be a preload. Require a marked active player in front.
    return p.card && !q.playing && (p.playing || p.owner === q.owner) && p.area >= q.area * .75;
  }));
  return winners.length === 1 ? winners[0].row : null;
}
