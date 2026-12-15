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

module.exports = {cacheGate, settleAndClose};
