import { readFileSync, writeFileSync } from 'node:fs';
import { isDeepStrictEqual } from 'node:util';

const repository = 'https://github.com/DRAN-X-DEV/DualWave';
const api = 'https://api.github.com/repos/DRAN-X-DEV/DualWave';
const manifestPath = new URL('../../docs/release-manifest.json', import.meta.url);
const root = new URL('../../', import.meta.url);
const tagPattern = /^v\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$/;
const packages = {
  'DualWave-Setup-x64.exe': 'x64',
  'DualWave-Portable-x64.zip': 'x64',
  'DualWave-Setup-arm64.exe': 'arm64',
  'DualWave-Portable-arm64.zip': 'arm64',
};

function requireThat(condition, message) {
  if (!condition) throw new Error(message);
}

async function publicRelease(tag) {
  requireThat(tagPattern.test(tag), 'Expected a version tag such as v0.9.0-beta.6');
  const headers = { Accept: 'application/vnd.github+json' };
  if (process.env.DUALWAVE_RELEASE_API_TOKEN) {
    headers.Authorization = `Bearer ${process.env.DUALWAVE_RELEASE_API_TOKEN}`;
  }
  const response = await fetch(`${api}/releases/tags/${tag}`, {
    headers,
    signal: AbortSignal.timeout(30000),
  });
  requireThat(response.ok, `Public release lookup failed: HTTP ${response.status}`);
  const release = await response.json();
  requireThat(release.tag_name === tag && !release.draft && release.published_at,
    'Download metadata requires a published release');
  return {
    version: tag.slice(1),
    status: release.prerelease ? 'public-prerelease' : 'public-release',
    releaseUrl: `${repository}/releases/tag/${tag}`,
    sourceUrl: `${repository}/archive/refs/tags/${tag}.zip`,
    assets: release.assets.filter(asset => asset.state === 'uploaded').map(asset => ({
      name: asset.name,
      architecture: packages[asset.name] ?? null,
      downloadUrl: asset.browser_download_url,
      sizeBytes: asset.size,
      sha256: asset.digest?.replace(/^sha256:/, ''),
    })).sort((first, second) => first.name.localeCompare(second.name, 'en')),
  };
}

function validate(manifest) {
  const tag = `v${manifest.version}`;
  requireThat(tagPattern.test(tag), 'Invalid manifest version');
  requireThat(['public-release', 'public-prerelease'].includes(manifest.status), 'Release must be public');
  requireThat(manifest.releaseUrl === `${repository}/releases/tag/${tag}`, 'Invalid release URL');
  requireThat(manifest.sourceUrl === `${repository}/archive/refs/tags/${tag}.zip`, 'Invalid source ZIP URL');
  const assets = new Map();
  for (const asset of manifest.assets) {
    const name = asset.name;
    requireThat(/^[\w.-]+$/.test(name) && !assets.has(name), `Invalid or duplicate asset: ${name}`);
    requireThat(asset.architecture === (packages[name] ?? null), `Invalid architecture: ${name}`);
    requireThat(asset.downloadUrl === `${repository}/releases/download/${tag}/${name}`, `Invalid URL: ${name}`);
    requireThat(Number.isSafeInteger(asset.sizeBytes) && asset.sizeBytes > 0, `Invalid size: ${name}`);
    requireThat(/^[a-f0-9]{64}$/.test(asset.sha256), `Invalid SHA-256: ${name}`);
    assets.set(name, asset);
  }
  for (const name of ['DualWave-Setup-x64.exe', 'DualWave-Portable-x64.zip', 'SHA256SUMS.txt']) {
    requireThat(assets.has(name), `Missing required asset: ${name}`);
  }

  const expectedUrls = new Set([manifest.releaseUrl, manifest.sourceUrl, assets.get('SHA256SUMS.txt').downloadUrl]);
  for (const [name, asset] of assets) {
    if (Object.hasOwn(packages, name)) expectedUrls.add(asset.downloadUrl);
  }

  for (const path of ['README.md', 'docs/index.html']) {
    const page = readFileSync(new URL(path, root), 'utf8');
    const urls = new Set([...page.matchAll(/https:\/\/github\.com\/DRAN-X-DEV\/DualWave\/(?:releases\/(?:tag|download)\/|archive\/refs\/tags\/)[^\s")<]+/g)].map(match => match[0]));
    requireThat(isDeepStrictEqual(urls, expectedUrls), `${path} download URLs differ from the manifest`);
    const versions = [...page.matchAll(/\b\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?\b/g)].map(match => match[0]);
    requireThat(versions.length > 0 && versions.every(version => version === manifest.version),
      `${path} version differs from the manifest`);
    for (const name of expectedUrls) {
      const asset = assets.get(name.split('/').at(-1));
      if (!asset?.architecture) continue;
      const size = `${(asset.sizeBytes / (1024 * 1024)).toFixed(1)} MiB`;
      const link = path === 'README.md'
        ? page.match(/[^\n]*?\]\(([^)]+)\)/g)?.find(line => line.endsWith(`](${name})`))
        : [...page.matchAll(/<a\b[^>]*href="([^"]+)"[^>]*>[\s\S]*?<\/a>/g)].find(match => match[1] === name)?.[0];
      requireThat(link?.includes(size), `${path} size label differs for ${asset.name}`);
    }
    const banner = /^\s*<a href="#download-and-installation"><strong>Download (.+)<\/strong><\/a>/m.exec(page);
    if (path === 'README.md') requireThat(banner?.[1] === manifest.version, 'README banner version differs');
  }
}

const [option, tag] = process.argv.slice(2);
if (option === '--refresh') {
  const release = await publicRelease(tag);
  writeFileSync(manifestPath, JSON.stringify(release, null, 2) + '\n');
  console.log(`Refreshed public download metadata for ${tag}`);
} else {
  requireThat(option === undefined || option === '--online', 'Use --refresh TAG or --online');
  const manifest = JSON.parse(readFileSync(manifestPath, 'utf8'));
  validate(manifest);
  if (option === '--online') {
    requireThat(isDeepStrictEqual(manifest, await publicRelease(`v${manifest.version}`)),
      'Manifest differs from the public GitHub release');
  }
  console.log(`README and website match the ${manifest.version} release manifest`);
}
