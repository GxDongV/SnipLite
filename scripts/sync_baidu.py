"""Mirror verified SnipLite releases. Never recreate or share the parent directory."""

import argparse
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import secrets
import sys
import time
from urllib.parse import urlencode, urlsplit


ROOT = "/SnipLite"
BLOCK = 4 * 1024 * 1024
PCS = "d.pcs.baidu.com"


class SyncError(Exception):
    pass


def upload_hosts(route):
    # Use only bare HTTPS origins from Baidu's upload routing service.
    hosts = []
    for name in ("servers", "server", "bak_servers"):
        entries = route.get(name)
        if not isinstance(entries, list):
            continue
        for entry in entries:
            url = entry.get("server") if isinstance(entry, dict) else None
            if isinstance(url, str):
                match = re.fullmatch(r"https://([a-z0-9-]+\.pcs\.baidu\.com)(?::443)?/?", url)
                if match and match[1] not in hosts and match[1] != PCS:
                    hosts.append(match[1])
    return hosts[:3] + [PCS]


def request(method, *, query=None, form=None, chunk=None, hosts=None, original_account=False):
    # Never mix credentials, follow redirects, or log URLs/bodies.
    host, path = "pan.baidu.com", "/rest/2.0/xpan/file"
    params = {"method": method, **(query or {})}
    token = os.getenv("BAIDU_ACCESS_TOKEN")
    if token and not original_account:
        params["access_token"] = token
    else:
        params["api_key"] = os.environ["BAIDUAPIKEY"]
    headers = {"User-Agent": "SnipLite-Release/1.0"}
    body = None
    if method == "uinfo":
        path = "/rest/2.0/xpan/nas"
    elif method == "filemetas":
        path = "/rest/2.0/xpan/multimedia"
    elif method == "locateupload":
        host, path = PCS, "/rest/2.0/pcs/file"
    elif chunk is not None:
        path = "/rest/2.0/pcs/superfile2"
        boundary = secrets.token_hex(24)
        headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
        body = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; '
                'filename="blob"\r\nContent-Type: application/octet-stream\r\n\r\n').encode()
        body += chunk + f"\r\n--{boundary}--\r\n".encode()
    elif form is not None:
        headers["Content-Type"] = "application/x-www-form-urlencoded"
        body = urlencode(form).encode()

    # Never blindly replay mkdir or finalization after a lost response.
    attempts = 3 if method in ("list", "precreate", "uinfo", "filemetas") else 1
    if chunk is not None:
        hosts = hosts or [PCS]
        attempts = 6
    for attempt in range(attempts):
        if chunk is not None:
            host = hosts[attempt % len(hosts)]
        conn = http.client.HTTPSConnection(host, timeout=90)
        try:
            conn.request("GET" if body is None else "POST", path + "?" + urlencode(params),
                         body=body, headers=headers)
            response = conn.getresponse()
            status = response.status
            raw = response.read()
            if chunk is not None and status == 403 and host != PCS:
                # Some regional servers require OAuth. Retry only on the SDK
                # endpoint, never replay a forbidden request on the same host.
                hosts[:] = [PCS]
            elif status != 429 and status < 500:
                break
        except (OSError, http.client.HTTPException):
            status = "network"
        finally:
            conn.close()
        if chunk is not None:
            print(f"Part {query['partseq']} on {host}: {status}, attempt {attempt + 1}/{attempts}",
                  flush=True)
        if attempt + 1 == attempts:
            raise SyncError(f"{method} failed ({status})")
        time.sleep(2 ** attempt)

    try:
        result = json.loads(raw)
    except ValueError:
        raise SyncError(f"{method} returned invalid JSON (HTTP {status})") from None
    if not isinstance(result, dict):
        raise SyncError(f"{method} returned invalid data")
    code = result.get("error_code") or result.get("errno", 0)
    if status != 200 or code:
        number = code if isinstance(code, int) else "unknown"
        if number in (31045, 20016, 20017, 110, 111):
            credential = "BAIDU_ACCESS_TOKEN" if "access_token" in params else "BAIDUAPIKEY"
            raise SyncError(f"{method} on {host} failed (HTTP {status}, code {number}). "
                            f"Check {credential} authorization for /SnipLite.")
        raise SyncError(f"{method} on {host} failed (HTTP {status}, code {number})")
    if chunk is not None and host != hosts[0]:
        hosts.remove(host)
        hosts.insert(0, host)
    return result


def listing(path):
    entries = {}
    while True:
        page = request("list", query={"dir": path, "start": len(entries), "limit": 100})
        items = page.get("list")
        if not isinstance(items, list):
            raise SyncError("Cannot read directory. Check BAIDUAPIKEY and /SnipLite access.")
        for item in items:
            name = item["server_filename"]
            if name in entries:
                raise SyncError("Inconsistent directory listing")
            entries[name] = item
        if len(items) < 100:
            return entries


def upload(file, folder):
    path = f"{folder}/{file.name}"
    params = {"path": path, "size": file.stat().st_size, "isdir": 0, "rtype": 0}
    with file.open("rb") as stream:
        blocks = [hashlib.md5(data).hexdigest() for data in iter(lambda: stream.read(BLOCK), b"")]
        pre = request("precreate", form={**params, "autoinit": 1, "block_list": json.dumps(blocks)})
        if pre.get("return_type") == 2:
            return
        upload_id = pre["uploadid"]
        try:
            route = request("locateupload", query={"path": path, "uploadid": upload_id,
                                                   "upload_version": "2.0"})
        except SyncError as error:
            print(f"{error}. Using default Baidu upload server.", flush=True)
            route = {}
        hosts = upload_hosts(route)
        print(f"Selected {hosts[0]} for upload", flush=True)
        for idx in pre["block_list"] or [0]:
            if not isinstance(idx, int) or not 0 <= idx < len(blocks):
                raise SyncError("Invalid upload block index")
            stream.seek(idx * BLOCK)
            part = request("upload", query={"type": "tmpfile", "path": path,
                           "uploadid": upload_id, "partseq": idx}, chunk=stream.read(BLOCK), hosts=hosts)
            if part["md5"].lower() != blocks[idx]:
                raise SyncError(f"Block checksum mismatch: {file.name}, part {idx}")
            blocks[idx] = part["md5"]
    request("create", form={**params, "uploadid": upload_id, "block_list": json.dumps(blocks)})


def download_digest(item, size):
    # A directory entry can have a masked MD5. Hash the actual file instead.
    fsid = item.get("fs_id")
    if type(fsid) is not int or fsid <= 0:
        raise SyncError("Cannot verify remote file ID.")
    meta = request("filemetas", query={"fsids": json.dumps([fsid]), "dlink": 1})
    entries = meta.get("list") or []
    if len(entries) != 1 or entries[0].get("fs_id") != fsid or entries[0].get("errno"):
        raise SyncError("Cannot verify file metadata.")
    link = entries[0].get("dlink") or ""
    for hop in range(5):
        url = urlsplit(link)
        if url.scheme != "https" or not re.fullmatch(
                r"(?:[a-z0-9-]+\.)+(?:pcs\.baidu\.com|baidupcs\.com)(?::443)?", url.netloc):
            raise SyncError("Unexpected Baidu download destination.")
        path = url.path + ("?" + url.query if url.query else "")
        # Only the original PCS request gets credentials. CDN links are signed.
        if hop == 0:
            if url.hostname != PCS:
                raise SyncError("Unexpected Baidu download origin.")
            token = os.getenv("BAIDU_ACCESS_TOKEN")
            auth = {"access_token": token} if token else {"api_key": os.environ["BAIDUAPIKEY"]}
            path += ("&" if url.query else "?") + urlencode(auth)
        conn = http.client.HTTPSConnection(url.hostname, timeout=90)
        try:
            conn.request("GET", path, headers={"User-Agent": "pan.baidu.com"})
            response = conn.getresponse()
            if response.status in (301, 302, 303, 307, 308):
                link = response.getheader("Location") or ""
                continue
            if response.status != 200:
                raise SyncError(f"Download failed (HTTP {response.status}).")
            digest = hashlib.sha256()
            remaining = size
            while data := response.read(min(1024 * 1024, remaining + 1)):
                remaining -= len(data)
                if remaining < 0:
                    break
                digest.update(data)
            if remaining:
                raise SyncError("Download length mismatch.")
            return digest.digest()
        finally:
            conn.close()
    raise SyncError("Too many download redirects.")


def verify(item, file):
    size = file.stat().st_size
    if item["isdir"] or item["size"] != size:
        raise SyncError(f"Size or type mismatch: {file.name}. Refusing to overwrite.")
    with file.open("rb") as stream:
        md5 = hashlib.file_digest(stream, "md5").hexdigest()
    if (item.get("md5") or "").lower() == md5:
        print(f"Verified {file.name} (size and MD5).", flush=True)
        return
    print(f"Listing MD5 unavailable or different, checking SHA-256: {file.name}", flush=True)
    with file.open("rb") as stream:
        expected = hashlib.file_digest(stream, "sha256").digest()
    for attempt in range(3):
        try:
            actual = download_digest(item, size)
            break
        except (OSError, http.client.HTTPException):
            if attempt == 2:
                raise SyncError(f"Download interrupted: {file.name}") from None
            time.sleep(2 ** attempt)
    if actual != expected:
        raise SyncError(f"SHA-256 mismatch: {file.name}. Refusing to overwrite.")
    print(f"Verified {file.name} (downloaded SHA-256).", flush=True)


def publish(tag, directory, root):
    if not re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+", tag):
        raise SyncError("Invalid release tag")
    # get-baidu-release.ps1 authenticates the manifest and each asset against GitHub.
    manifest = directory / "SHA256SUMS.txt"
    files = []
    for line in manifest.read_text(encoding="utf-8-sig").splitlines():
        digest, _, name = line.partition("  ")
        if not re.fullmatch(re.escape(f"SnipLite-{tag[1:]}-win-x64-setup") +
                            r"(-enhanced)?(-offline)?\.exe", name):
            raise SyncError("Unexpected installer name")
        file = directory / name
        with file.open("rb") as stream:
            if hashlib.file_digest(stream, "sha256").hexdigest() != digest.lower():
                raise SyncError(f"Installer checksum mismatch: {name}")
        files.append(file)
    if len(files) != 4 or len(set(files)) != 4:
        raise SyncError("Expected four different installers")
    files.append(manifest)

    target = f"{ROOT}/{tag}"
    if tag not in root:
        created = request("create", form={"path": target, "isdir": 1, "rtype": 0})
        if created.get("path") != target:
            raise SyncError("Unexpected version directory")
    elif not root[tag]["isdir"]:
        raise SyncError("Version path is occupied by a file")
    existing = listing(target)
    # Check all conflicts before adding anything to an existing version.
    for file in files:
        if file.name in existing:
            verify(existing[file.name], file)
    for file in files:
        if file.name not in existing:
            print(f"Uploading {file.name}", flush=True)
            upload(file, target)
            for delay in (0, 2, 5):
                time.sleep(delay)
                item = listing(target).get(file.name)
                if item:
                    verify(item, file)
                    break
            else:
                raise SyncError(f"Upload not visible: {file.name}")
    print(f"Verified {target} on Baidu Netdisk.")


def check_access():
    if not os.getenv("BAIDUAPIKEY"):
        raise SyncError("Missing Actions secret BAIDUAPIKEY")
    if os.getenv("BAIDU_ACCESS_TOKEN"):
        # Bind the full upload session to the same account as the existing share.
        original = str(request("uinfo", original_account=True).get("uk", ""))
        current = str(request("uinfo").get("uk", ""))
        if not re.fullmatch("[1-9][0-9]*", original) or current != original:
            raise SyncError("Cannot confirm OAuth access to the original Baidu account. Stopping.")
        print("OAuth account matches the original Baidu account.")
    else:
        print("Using Baidu API Key authentication.")
    return listing(ROOT)


def main():
    parser = argparse.ArgumentParser()
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--check", action="store_true")
    mode.add_argument("--publish", metavar="TAG")
    args = parser.parse_args()
    root = check_access()
    print("Read /SnipLite successfully. Write access and public sharing are untested.")
    if args.publish:
        publish(args.publish, Path(os.environ["RUNNER_TEMP"]) / args.publish, root)


if __name__ == "__main__":
    try:
        main()
    except SyncError as error:
        sys.exit(str(error))
    except Exception as error:
        # Third-party errors can contain the authenticated request URL.
        sys.exit(f"Sync failed ({type(error).__name__}). Check API response format and release files.")
