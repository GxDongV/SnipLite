"""Rotate Baidu OAuth credentials on GitHub Actions without logging token responses."""

from datetime import datetime, timedelta, timezone
import http.client
import json
import os
import subprocess
import sys
import time
from urllib.parse import urlencode

import sync_baidu
from sync_baidu import SyncError


REPO = "GxDongV/SnipLite"
ACCESS = "BAIDU_ACCESS_TOKEN"
REFRESH = "BAIDU_REFRESH_TOKEN"
CODE = "BAIDU_AUTH_CODE"
INTERVAL = timedelta(days=14)


def required(name):
    value = os.getenv(name, "").strip()
    if not value or any(ch.isspace() for ch in value):
        raise SyncError(f"Missing or invalid {name}.")
    return value


def github(*args, value=""):
    # gh encrypts secret values locally. Only pass them through stdin.
    env = {key: os.environ[key] for key in ("PATH", "HOME") if key in os.environ}
    env.update(GH_TOKEN=required("BAIDU_SECRETS_WRITER"), GH_PROMPT_DISABLED="1",
               GH_NO_UPDATE_NOTIFIER="1")
    result = subprocess.run(["gh", *args], input=value, capture_output=True,
                            text=True, env=env, timeout=25)
    if result.returncode:
        raise SyncError("GitHub Secrets operation failed. Check writer expiry and repository permissions.")
    return result.stdout


def save(name, value):
    for attempt in range(3):
        try:
            github("secret", "set", name, "--repo", REPO, value=value)
            return
        except (SyncError, subprocess.TimeoutExpired):
            if attempt == 2:
                raise SyncError(f"Could not save {name}. Check Secrets write access.") from None
            time.sleep(2 ** attempt)


def exchange(mode):
    params = {"client_id": required("APPKEY"), "client_secret": required("SECRETKEY")}
    if mode == "authorize":
        params.update(grant_type="authorization_code", code=required(CODE), redirect_uri="oob")
    else:
        params.update(grant_type="refresh_token", refresh_token=required(REFRESH))
    # Only contact Baidu directly. A code or rotating refresh token may be single-use.
    conn = http.client.HTTPSConnection("openapi.baidu.com", timeout=30)
    try:
        conn.request("GET", "/oauth/2.0/token?" + urlencode(params))
        response = conn.getresponse()
        payload = json.loads(response.read(65536))
    finally:
        conn.close()
    if response.status != 200 or not isinstance(payload, dict) or payload.get("error"):
        raise SyncError("Baidu OAuth exchange failed. Check the app and authorize again if expired.")
    access = payload.get("access_token")
    refresh = payload.get("refresh_token")
    if not refresh and mode == "renew":
        refresh = required(REFRESH)  # OAuth may keep the existing refresh token.
    if not all(isinstance(t, str) and t and not any(c.isspace() for c in t)
               for t in (access, refresh)):
        raise SyncError("Baidu did not issue usable credentials. Use authorization code mode.")
    if int(payload.get("expires_in", 0)) < 22 * 86400:
        raise SyncError("Unexpectedly short OAuth lifetime. Review the renewal schedule.")
    return access, refresh


def run(mode, now):
    if mode not in ("check", "authorize", "renew"):
        raise SyncError("Invalid renewal mode.")
    if mode == "renew" and os.getenv("GITHUB_EVENT_NAME") == "schedule" and not os.getenv(REFRESH):
        print("::warning::Renewal not initialized. Run authorize with BAIDU_AUTH_CODE.")
        return
    for name in ("APPKEY", "SECRETKEY", "BAIDUAPIKEY"):
        required(name)
    if mode == "renew" and not os.getenv(REFRESH):
        raise SyncError("No refresh token yet. Run authorize once with BAIDU_AUTH_CODE.")
    base = f"repos/{REPO}/actions/secrets"
    github("api", base + "/public-key", "--silent")
    if mode == "check":
        print("App settings and GitHub Secrets read access checked. No changes made.")
        return
    if mode == "renew":
        info = json.loads(github("api", base + "/" + ACCESS))
        updated = datetime.fromisoformat(info["updated_at"])
        if now - updated < INTERVAL:
            print("Access token was updated within 14 days. No renewal needed.")
            return
    access, refresh = exchange(mode)
    os.environ[ACCESS] = access
    sync_baidu.check_access()
    # Save the replacement refresh token first, so a failed access write can recover.
    save(REFRESH, refresh)
    save(ACCESS, access)
    print("Baidu OAuth renewal credentials saved. Account and /SnipLite verified.")


if __name__ == "__main__":
    try:
        run(os.environ["MODE"], datetime.now(timezone.utc))
    except SyncError as error:
        sys.exit(str(error))
    except Exception as error:
        sys.exit(f"Renewal failed ({type(error).__name__}). No response data logged.")
