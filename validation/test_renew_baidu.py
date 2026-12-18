"""Offline tests of the SnipLite renewal workflow. No network or real secrets."""

from datetime import datetime, timezone
import json
from pathlib import Path
import sys
import unittest
from unittest.mock import Mock, patch
from urllib.parse import parse_qs, urlsplit

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
import renew_baidu as renew


class RenewalTest(unittest.TestCase):
    def setUp(self):
        self.now = datetime(2026, 12, 18, tzinfo=timezone.utc)
        self.enterContext(patch.dict(renew.os.environ, clear=True, APPKEY="client",
                                    SECRETKEY="private", BAIDUAPIKEY="original",
                                    BAIDU_AUTH_CODE="one+time", BAIDU_REFRESH_TOKEN="old",
                                    BAIDU_SECRETS_WRITER="writer"))
        self.proc = self.enterContext(patch.object(renew.subprocess, "run"))
        self.proc.return_value = Mock(returncode=0, stdout='{"updated_at":"2026-12-04T00:00:00Z"}')
        self.connect = self.enterContext(patch.object(renew.http.client, "HTTPSConnection"))
        self.conn = self.connect.return_value
        self.response = self.conn.getresponse.return_value
        self.response.status = 200
        self.tokens = dict(access_token="new-access", refresh_token="new-refresh", expires_in=2592000)
        self.response.read.return_value = json.dumps(self.tokens)
        self.check = self.enterContext(patch.object(renew.sync_baidu, "check_access"))
        self.sleep = self.enterContext(patch.object(renew.time, "sleep"))

    def writes(self):
        return [(call.args[0][3], call.kwargs["input"]) for call in self.proc.call_args_list
                if call.args[0][1:3] == ["secret", "set"]]

    def params(self):
        return parse_qs(urlsplit(self.conn.request.call_args.args[1]).query)

    def test_initial_authorization(self):
        del renew.os.environ[renew.REFRESH]
        renew.run("authorize", self.now)
        self.connect.assert_called_once_with("openapi.baidu.com", timeout=30)
        self.assertEqual(self.params(), {"grant_type": ["authorization_code"], "code": ["one+time"],
                                        "redirect_uri": ["oob"], "client_id": ["client"],
                                        "client_secret": ["private"]})
        self.check.assert_called_once()
        self.assertEqual(renew.os.environ[renew.ACCESS], "new-access")
        self.assertEqual(self.writes(), [(renew.REFRESH, "new-refresh"), (renew.ACCESS, "new-access")])
        for call in self.proc.call_args_list:
            self.assertNotIn("new-", str(call.args))
            self.assertEqual(call.kwargs["env"]["GH_TOKEN"], "writer")
            self.assertNotIn("SECRETKEY", call.kwargs["env"])
            self.assertNotIn(renew.ACCESS, call.kwargs["env"])

    def test_renew_and_rotate_at_day_14(self):
        renew.run("renew", self.now)
        self.assertEqual(self.params()["refresh_token"], ["old"])
        self.assertNotIn("code", self.params())
        self.assertEqual(self.writes(), [(renew.REFRESH, "new-refresh"), (renew.ACCESS, "new-access")])

    def test_reuse_when_no_rotation(self):
        del self.tokens["refresh_token"]
        self.response.read.return_value = json.dumps(self.tokens)
        renew.run("renew", self.now)
        self.assertEqual(self.writes()[0], (renew.REFRESH, "old"))

    def test_check_and_not_due_do_not_exchange(self):
        renew.run("check", self.now)
        self.proc.return_value.stdout = '{"updated_at":"2026-12-04T00:00:01Z"}'
        renew.run("renew", self.now)
        self.connect.assert_not_called()
        self.assertEqual(self.writes(), [])

    def test_unverified_account_does_not_replace_secrets(self):
        self.check.side_effect = renew.SyncError("Account mismatch")
        with self.assertRaisesRegex(renew.SyncError, "Account"):
            renew.run("authorize", self.now)
        self.assertEqual(self.writes(), [])

    def test_error_does_not_print_response_or_retry_exchange(self):
        self.response.read.return_value = '{"error":"invalid_grant","error_description":"sensitive"}'
        with self.assertRaises(renew.SyncError) as exc:
            renew.run("renew", self.now)
        self.assertNotIn("sensitive", str(exc.exception))
        self.assertEqual(self.conn.request.call_count, 1)
        self.assertEqual(self.writes(), [])

    def test_writer_failure_stops_before_exchange(self):
        self.proc.return_value.returncode = 1
        with self.assertRaisesRegex(renew.SyncError, "GitHub Secrets"):
            renew.run("renew", self.now)
        self.connect.assert_not_called()

    def test_schedule_before_initialization_makes_no_requests(self):
        del renew.os.environ[renew.REFRESH]
        renew.os.environ["GITHUB_EVENT_NAME"] = "schedule"
        renew.run("renew", self.now)
        self.connect.assert_not_called()
        self.proc.assert_not_called()

    def test_failed_refresh_write_preserves_access_secret(self):
        self.proc.side_effect = [Mock(returncode=0)] + [Mock(returncode=1)] * 3
        with self.assertRaisesRegex(renew.SyncError, renew.REFRESH):
            renew.run("authorize", self.now)
        self.assertEqual(self.writes(), [(renew.REFRESH, "new-refresh")] * 3)
        self.assertEqual(self.conn.request.call_count, 1)

    def test_initial_exchange_requires_refresh_token(self):
        del self.tokens["refresh_token"]
        self.response.read.return_value = json.dumps(self.tokens)
        with self.assertRaisesRegex(renew.SyncError, "authorization code"):
            renew.run("authorize", self.now)
        self.assertEqual(self.writes(), [])


if __name__ == "__main__":
    unittest.main()
