'use strict';
// Passive parsing only. Never opens Office, executes macros, or follows document links.
const WordExtractor = require('word-extractor');
const maxBytes = Number(process.argv[2]);
const maxChars = Number(process.argv[3]);
if (!Number.isSafeInteger(maxBytes) || !Number.isSafeInteger(maxChars) || maxBytes < 1 || maxChars < 1) process.exit(2);
const pieces = [];
let size = 0;
process.stdin.on('data', chunk => {
  size += chunk.length;
  if (size > maxBytes) process.exit(2);
  pieces.push(chunk);
});
process.stdin.on('end', async () => {
  try {
    const document = await new WordExtractor().extract(Buffer.concat(pieces));
    const sections = [document.getBody(), document.getFootnotes(), document.getEndnotes(),
      document.getHeaders({ includeFooters: false }), document.getFooters(), document.getTextboxes()];
    const text = [...new Set(sections.filter(value => typeof value === 'string' && value.trim()))].join('\n');
    if (text.length > maxChars) { process.stdout.write('{"tooLarge":true}'); return; }
    process.stdout.write(JSON.stringify({ text }));
  } catch {
    process.exitCode = 2;
  }
});
