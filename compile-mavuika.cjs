// Reproduce the imported event sequence without downloading or sending input.
const fs = require('fs');
const path = require('path');
const file = path.join(__dirname, 'mavuika-plan.json');
const plan = JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
const events = [], held = new Set();
const push = (key, down) => {
  if (down ? held.has(key) : !held.has(key)) throw Error('Unpaired source key: ' + key);
  if (down) held.add(key); else held.delete(key);
  events.push([(key === 's' ? 'k' : 'm') + (down ? 'd' : 'u'), key, 0]);
};
const wait = ms => {
  if (!events.length) throw Error('Unexpected initial wait');
  events[events.length - 1][2] += ms;
};
let offset = 0;
for (const match of plan.macro.matchAll(/\{WAITMS:(\d+)\}|\{HOLDMS:(\d+)\}s|\{(LMB)(D|U)\}|\{RMB\}/g)) {
  if (match.index !== offset) throw Error('Unsupported source at ' + offset);
  offset += match[0].length;
  if (match[1]) wait(Number(match[1]));
  else if (match[2]) { push('s', true); wait(Number(match[2])); push('s', false); }
  else if (match[3]) push('left', match[4] === 'D');
  else { push('right', true); wait(17); push('right', false); }
}
if (offset !== plan.macro.length || held.size) throw Error('Incomplete source');
const duration = events.reduce((sum, event) => sum + event[2], 0);
if (JSON.stringify(events) !== JSON.stringify(plan.events) || duration !== plan.durationMs)
  throw Error('Stored events differ from the original macro conversion');
console.log(`PASS: source conversion matches ${events.length} events, ${duration} ms; no input sent`);
