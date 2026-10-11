"""Prepare source assets in an existing draft; publication remains a separate review.

Complies with the repository's GeurtsTechnicalTechnique and folder contracts.
Uses only the transient workflow token and never changes a tag or published release.
"""
import hashlib
import json
import os
import pathlib
import re
import subprocess
import tempfile
import urllib.parse
import urllib.request


repository = os.environ['GITHUB_REPOSITORY']
version = os.environ['RELEASE_VERSION']
commit = os.environ['EXPECTED_COMMIT']
allowed = {'Geurtsy/com.geurts.gameforge.god', 'Geurtsy/com.geurts.gameforge.steam',
           'Geurtsy/GeurtsGameForge_Commandments'}
if repository not in allowed or not re.fullmatch(r'\d+\.\d+\.\d+', version) or not re.fullmatch(r'[0-9a-f]{40}', commit):
    raise SystemExit('Invalid owner, version or exact commit.')
if os.environ.get('GITHUB_EVENT_NAME') != 'workflow_dispatch' or os.environ.get('GITHUB_REF') != 'refs/heads/main':
    raise SystemExit('Archive preparation requires a manual main workflow.')
base = 'https://api.github.com/repos/' + repository
headers = {'Authorization': 'Bearer ' + os.environ['GH_TOKEN'],
           'Accept': 'application/vnd.github+json', 'X-GitHub-Api-Version': '2026-03-10',
           'User-Agent': 'GeurtsGameForge-draft-archive'}


def api(url, method='GET', data=None, content_type='application/json'):
    target = urllib.parse.urlsplit(url)
    if target.scheme != 'https' or target.hostname not in {'api.github.com', 'uploads.github.com'} or not target.path.startswith('/repos/' + repository + '/'):
        raise RuntimeError('Endpoint escapes the owning repository.')
    request_headers = dict(headers)
    if data is not None:
        request_headers['Content-Type'] = content_type
    request = urllib.request.Request(url, data=data, headers=request_headers, method=method)
    with urllib.request.urlopen(request, timeout=120) as response:
        body = response.read()
        return json.loads(body) if body else None


def verify_identity():
    if api(base + '/git/ref/heads/main')['object']['sha'] != commit:
        raise RuntimeError('Main changed after validation.')
    tag_object = api(base + '/git/ref/tags/v' + version)['object']
    if tag_object['type'] == 'tag':
        tag_object = api(base + '/git/tags/' + tag_object['sha'])['object']
    if tag_object['type'] != 'commit' or tag_object['sha'] != commit:
        raise RuntimeError('Release tag differs from validated source.')
    releases = api(base + '/releases?per_page=100')
    matches = [release for release in releases if release['tag_name'] == 'v' + version]
    if len(matches) != 1 or not matches[0]['draft'] or matches[0].get('immutable') or matches[0]['target_commitish'] != commit:
        raise RuntimeError('An exact, unpublished draft release is required.')
    return matches[0]


if subprocess.check_output(['git', 'rev-parse', 'HEAD'], text=True).strip() != commit:
    raise SystemExit('Checked out source does not match validation.')
release = verify_identity()
with tempfile.TemporaryDirectory(prefix='geurts-draft-archive-') as temporary:
    archive_name = repository.split('/')[1] + '-' + version + '.zip'
    archive = pathlib.Path(temporary) / archive_name
    # Stored ZIP entries make the archive independent of runner zlib versions.
    subprocess.run(['git', 'archive', '--format=zip', '-0', '--output=' + str(archive), commit], check=True)
    archive_bytes = archive.read_bytes()
    checksum_bytes = (hashlib.sha256(archive_bytes).hexdigest() + '  ' + archive_name + '\r\n').encode('utf-8')
    for name, payload, content_type in ((archive_name, archive_bytes, 'application/zip'),
                                      (archive_name + '.sha256', checksum_bytes, 'text/plain')):
        release = verify_identity()
        matches = [asset for asset in release['assets'] if asset['name'] == name]
        digest = 'sha256:' + hashlib.sha256(payload).hexdigest()
        if len(matches) == 1 and matches[0]['state'] == 'uploaded' and matches[0].get('digest') == digest:
            print('Verified existing draft asset: ' + name + ' ' + digest)
            continue
        if len(matches) == 1 and matches[0]['state'] == 'starter' and matches[0]['size'] == 0:
            api(base + '/releases/assets/' + str(matches[0]['id']), method='DELETE')
        elif matches:
            raise RuntimeError('Existing draft asset differs; explicit reconciliation is required.')
        upload = release['upload_url'].split('{')[0] + '?name=' + urllib.parse.quote(name)
        uploaded = api(upload, method='POST', data=payload, content_type=content_type)
        if uploaded['state'] != 'uploaded' or uploaded['size'] != len(payload) or uploaded.get('digest') != digest:
            raise RuntimeError('Uploaded draft asset verification failed.')
        print('Prepared draft asset: ' + name + ' ' + digest)
verify_identity()
print('Source assets prepared. Release remains a draft for local verification and publication.')
