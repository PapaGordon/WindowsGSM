// Made by PapaGordon
// Builds the GitHub wiki pages from docs/. The docs folder stays the only source:
// edit the pages there, then run  node tools/build-wiki.cjs <output folder>
// and copy the result into the wiki repository.
'use strict';

const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..');
const docsDir = path.join(root, 'docs');
const outDir = path.resolve(process.argv[2] || path.join(root, 'publish', 'wiki'));

// Repository address comes from AppInfo.cs, so a renamed repository needs no change here
const appInfo = fs.readFileSync(path.join(root, 'WindowsGSM', 'AppInfo.cs'), 'utf8');
const repoMatch = appInfo.match(/Repository\s*=\s*"([^"]+)"/);
if (!repoMatch) throw new Error('Repository not found in AppInfo.cs');
const repoUrl = repoMatch[1];

function listMarkdown(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) return listMarkdown(full);
    return entry.name.endsWith('.md') ? [full] : [];
  });
}

function titleOf(text, file) {
  const match = text.match(/^# (.+)$/m);
  if (!match) throw new Error('No title in ' + file);
  return match[1].trim();
}

// Wiki page names: the page title without characters GitHub handles badly in file names
function pageName(title) {
  return title.replace(/\./g, ' ').replace(/[^A-Za-z0-9 \-]/g, '').trim().replace(/\s+/g, '-');
}

const files = listMarkdown(docsDir);
const pages = new Map();
for (const file of files) {
  // Git on Windows may check the pages out with CRLF line ends
  const text = fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n');
  const rel = path.relative(docsDir, file).split(path.sep).join('/');
  const title = titleOf(text, rel);
  const name = rel === 'README.md' ? 'Home' : pageName(title);
  for (const other of pages.values()) {
    if (other.name === name) throw new Error('Two pages would be called ' + name);
  }
  pages.set(path.normalize(file), { file, rel, text, title, name });
}

function rewriteLinks(page) {
  return page.text.replace(/\]\(([^)\s]+)\)/g, (whole, link) => {
    if (/^(https?:|mailto:|#)/.test(link)) return whole;
    const [target, anchor] = link.split('#');
    const absolute = path.normalize(path.join(path.dirname(page.file), target));
    const other = pages.get(absolute);
    if (other) return '](' + other.name + (anchor ? '#' + anchor : '') + ')';
    if (!fs.existsSync(absolute)) throw new Error('Broken link in ' + page.rel + ': ' + link);
    // Everything outside docs/ is linked in the repository
    const repoPath = path.relative(root, absolute).split(path.sep).join('/');
    const kind = fs.statSync(absolute).isDirectory() ? 'tree' : 'blob';
    // Pictures need the file itself, not its page on GitHub
    const raw = /\.(png|jpe?g|gif|webp|svg)$/i.test(repoPath) ? '?raw=true' : '';
    return '](' + repoUrl + '/' + kind + '/main/' + repoPath + raw + (anchor ? '#' + anchor : '') + ')';
  });
}

fs.rmSync(outDir, { recursive: true, force: true });
fs.mkdirSync(outDir, { recursive: true });

const note = '\n\n---\n\nThis page is a copy of [`docs/' + '%REL%' + '`](' + repoUrl + '/blob/main/docs/%REL%). To change it, edit that file.\n';
for (const page of pages.values()) {
  const body = rewriteLinks(page).trimEnd() + note.replace(/%REL%/g, page.rel);
  fs.writeFileSync(path.join(outDir, page.name + '.md'), body);
}

// Sidebar: the sections and links of the start page, without the descriptions
const home = [...pages.values()].find((page) => page.name === 'Home');
const sidebar = ['**[' + home.title + '](Home)**', ''];
for (const line of rewriteLinks(home).split('\n')) {
  const heading = line.match(/^## (.+)$/);
  const item = line.match(/^- (\[[^\]]+\]\([^)]+\))/);
  if (heading) sidebar.push('', '**' + heading[1] + '**', '');
  else if (item) sidebar.push('- ' + item[1]);
}
fs.writeFileSync(path.join(outDir, '_Sidebar.md'), sidebar.join('\n').replace(/\n{3,}/g, '\n\n') + '\n');

fs.writeFileSync(
  path.join(outDir, '_Footer.md'),
  'WindowsGSM Evolved is built on [WindowsGSM](https://github.com/WindowsGSM/WindowsGSM) by TatLead and ' +
    '[the fork](https://github.com/Raziel7893/WindowsGSM) by Raziel7893. Developed further by [MeFriendos](https://mefriendos.de/). ' +
    'Free software under the [MIT License](' + repoUrl + '/blob/main/LICENSE).\n'
);

console.log(pages.size + ' pages written to ' + outDir);
