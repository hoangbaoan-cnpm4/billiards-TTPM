import { copyFile, mkdir } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';

const files = [
  ['node_modules/@alpinejs/csp/dist/cdn.min.js', 'wwwroot/lib/vendor/alpinejs/alpine.min.js'],
  ['node_modules/htmx.org/dist/htmx.min.js', 'wwwroot/lib/vendor/htmx/htmx.min.js'],
  ['node_modules/sortablejs/Sortable.min.js', 'wwwroot/lib/vendor/sortablejs/Sortable.min.js'],
  ['node_modules/@microsoft/signalr/dist/browser/signalr.min.js', 'wwwroot/lib/vendor/signalr/signalr.min.js'],
  ['node_modules/chart.js/dist/chart.umd.min.js', 'wwwroot/lib/vendor/chartjs/chart.umd.min.js'],
  ['node_modules/bootstrap-icons/font/bootstrap-icons.min.css', 'wwwroot/lib/vendor/bootstrap-icons/font/bootstrap-icons.min.css'],
  ['node_modules/bootstrap-icons/font/fonts/bootstrap-icons.woff', 'wwwroot/lib/vendor/bootstrap-icons/font/fonts/bootstrap-icons.woff'],
  ['node_modules/bootstrap-icons/font/fonts/bootstrap-icons.woff2', 'wwwroot/lib/vendor/bootstrap-icons/font/fonts/bootstrap-icons.woff2']
];

for (const [source, destination] of files) {
  const target = resolve(destination);
  await mkdir(dirname(target), { recursive: true });
  await copyFile(resolve(source), target);
}

console.log(`Copied ${files.length} pinned vendor assets.`);
