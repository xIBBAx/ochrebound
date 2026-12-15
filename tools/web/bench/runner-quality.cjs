'use strict';

// Only cold/seed and immediate warm require these cache classifications.
// An actual aged visit may retain none of its seed entries; that is evidence.
function cacheGate(label, result, pairedColdBuild) {
  if (!['cold','warm','seed'].includes(label)) return [];
  const before = result?.before;
  const entries = before?.cache?.entries;
  if (!before?.cache?.available || !entries || !before.build)
    return ['build cache state unavailable'];
  if (label !== 'warm')
    return Object.values(entries).some(list => list.length > 0) ? ['cold visit had pre-existing build cache entries'] : [];
  const reasons = [];
  if (before.build !== pairedColdBuild) reasons.push('build changed between cold and warm visits');
  if (!entries['ochrebound-build-' + before.build]?.length)
    reasons.push('current-build cache not observed on immediate return');
  return reasons;
}

// An invalid measurement is already saved. Do not settle a crashed page or let
// secondary cleanup failures replace the primary measurement error.
async function settleAndClose(page, valid, pageCrashed) {
  if (valid) {
    if (pageCrashed || page.isClosed()) throw Error('Browser page closed after measurement, before settling');
    await page.waitForTimeout(10000);
  }
  if (!page.isClosed()) {
    try { await page.close(); }
    catch (e) { if (valid && !pageCrashed) throw e; }
  }
}

// Playwright's wait operation supplies the per-mark timeout. We also reject
// observations outside the monotonic phase and total budgets (even if the
// renderer reports late after a long main-thread block).
async function waitForBoot(waitForMark, limits, progress, now = () => performance.now()) {
  const start = now();
  const hardDeadline = start + limits.totalMs;
  progress.limits = {...limits};
  progress.observedMs = {};
  const wait = async (mark, maxMs) => {
    progress.phase = mark;
    const current = now();
    const deadline = Math.min(hardDeadline, current + maxMs);
    const waitMs = Math.floor(deadline - current);
    if (waitMs <= 0) throw Error(mark + ': total boot deadline reached');
    try { await waitForMark(mark, waitMs); }
    catch (cause) { throw Error(mark + ' was not observed before its ' + waitMs + ' ms deadline: ' + cause, {cause}); }
    if (now() > deadline) throw Error(mark + ' arrived after its deadline');
    progress.observedMs[mark] = Math.round(now() - start);
  };
  if (limits.filmMs !== undefined) await wait('film-end', limits.filmMs);
  await wait('playable', limits.postFilmMs ?? limits.totalMs);
  progress.phase = 'complete';
}

module.exports = {cacheGate, settleAndClose, waitForBoot};
