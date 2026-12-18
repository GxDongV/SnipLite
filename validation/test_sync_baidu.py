"""Offline checks for the release mirror. No credentials or network required."""

import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch
from urllib.parse import parse_qs, urlsplit

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
import sync_baidu as sync


@patch.dict(sync.os.environ, BAIDUAPIKEY="offline-test", BAIDU_ACCESS_TOKEN="")
@patch.object(sync.time, "sleep")
@patch.object(sync.http.client, "HTTPSConnection")
class TransportTest(unittest.TestCase):
    def test_download_checks_id_and_never_attaches_token_to_cdn(self, connect, sleep):
        first, second = Mock(), Mock()
        connect.side_effect = [first, second]
        first.getresponse.return_value.status = 302
        first.getresponse.return_value.getheader.return_value = "https://nd1.baidupcs.com/file/abc?sign=demo"
        second.getresponse.return_value.status = 200
        second.getresponse.return_value.read.side_effect = [b"test", b""]
        meta = {"list": [{"fs_id": 1, "dlink": "https://d.pcs.baidu.com/file/abc?x=1"}]}
        with patch.object(sync, "request", return_value=meta), \
             patch.dict(sync.os.environ, BAIDU_ACCESS_TOKEN="mock-token"):
            self.assertEqual(sync.download_digest({"fs_id": 1}, 4), hashlib.sha256(b"test").digest())
            with self.assertRaisesRegex(sync.SyncError, "metadata"):
                sync.download_digest({"fs_id": 2}, 4)
        self.assertIn("access_token=mock-token", first.request.call_args.args[1])
        self.assertEqual(second.request.call_args.args[1], "/file/abc?sign=demo")

    def test_download_rejects_untrusted_redirect(self, connect, sleep):
        response = connect.return_value.getresponse.return_value
        response.status = 302
        response.getheader.return_value = "https://nd1.baidupcs.com.evil.test/file/abc"
        meta = {"list": [{"fs_id": 1, "dlink": "https://d.pcs.baidu.com/file/abc"}]}
        with patch.object(sync, "request", return_value=meta), \
             self.assertRaisesRegex(sync.SyncError, "destination"):
            sync.download_digest({"fs_id": 1}, 4)
        self.assertEqual(connect.call_count, 1)

    def test_oauth_only_after_account_check(self, connect, sleep):
        response = connect.return_value.getresponse.return_value
        response.status = 200
        response.read.side_effect = [b'{"uk":123}', b'{"uk":"123"}', b'{"list":[]}',
                                     b'{}', b'{}', b'{"md5":"ok"}', b'{}']
        with patch.dict(sync.os.environ, BAIDU_ACCESS_TOKEN="mock+token"), \
             patch.object(sys, "argv", ["sync_baidu.py", "--check"]):
            sync.main()
            sync.request("precreate", form={})
            sync.request("locateupload")
            sync.request("upload", query={"partseq": 0}, chunk=b"file")
            sync.request("create", form={})
        urls = [urlsplit(c.args[1]) for c in connect.return_value.request.call_args_list]
        self.assertEqual([u.path for u in urls[:2]], ["/rest/2.0/xpan/nas"] * 2)
        self.assertEqual(parse_qs(urls[0].query), {"method": ["uinfo"], "api_key": ["offline-test"]})
        for url in urls[1:]:
            params = parse_qs(url.query)
            self.assertNotIn("api_key", params)
            self.assertEqual(params["access_token"], ["mock+token"])

    def test_unconfirmed_account_stops_before_file_access(self, connect, sleep):
        response = connect.return_value.getresponse.return_value
        response.status = 200
        for identity in (b'{"uk":456}', b'{}', b'{"errno":111}'):
            connect.reset_mock()
            response.read.side_effect = [b'{"uk":123}', identity]
            with patch.dict(sync.os.environ, BAIDU_ACCESS_TOKEN="mock-secret"), \
                 patch.object(sys, "argv", ["sync_baidu.py", "--publish", "v1.2.3"]), \
                 self.assertRaises(sync.SyncError) as err:
                sync.main()
            self.assertNotIn("mock-secret", str(err.exception))
            self.assertEqual(connect.call_count, 2)
            sleep.assert_not_called()

    def test_part_timeout_uses_another_baidu_server(self, connect, sleep):
        first, second = Mock(), Mock()
        connect.side_effect = [first, second]
        first.getresponse.return_value.status = 504
        second.getresponse.return_value.status = 200
        second.getresponse.return_value.read.return_value = b'{"md5":"ok"}'
        hosts = sync.upload_hosts({"servers": [{"server": "https://c.pcs.baidu.com"}]})
        result = sync.request("upload", query={"partseq": 2}, chunk=b"test", hosts=hosts)
        self.assertEqual(result["md5"], "ok")
        self.assertEqual(hosts[0], sync.PCS)
        self.assertEqual([c.args[0] for c in connect.call_args_list],
                         ["c.pcs.baidu.com", "d.pcs.baidu.com"])
        self.assertEqual(first.request.call_args, second.request.call_args)
        sleep.assert_called_once_with(1)

    def test_invalid_routes_use_only_sdk_endpoint(self, connect, sleep):
        bad = ["http://c.pcs.baidu.com", "https://c.pcs.baidu.com.evil.test",
               "https://evil.test@c.pcs.baidu.com", "https://c.pcs.baidu.com:444",
               "https://c.pcs.baidu.com/path", None]
        self.assertEqual(sync.upload_hosts({"servers": [{"server": url} for url in bad]}),
                         ["d.pcs.baidu.com"])

    def test_forbidden_node_falls_back_once(self, connect, sleep):
        response = connect.return_value.getresponse.return_value
        response.status = 403
        response.read.return_value = b'{"error_code":31045}'
        hosts = ["c.pcs.baidu.com", sync.PCS]
        with self.assertRaisesRegex(sync.SyncError, "31045"):
            sync.request("upload", query={"partseq": 0}, chunk=b"test", hosts=hosts)
        self.assertEqual([c.args[0] for c in connect.call_args_list],
                         ["c.pcs.baidu.com", "d.pcs.baidu.com"])
        self.assertEqual(hosts, [sync.PCS])

    def test_create_not_replayed(self, connect, sleep):
        connect.return_value.getresponse.return_value.status = 504
        with self.assertRaisesRegex(sync.SyncError, "504"):
            sync.request("create", form={"isdir": 1})
        self.assertEqual(connect.call_count, 1)
        sleep.assert_not_called()


class MirrorTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.directory = Path(temp.name)
        self.tag = "v1.2.3"
        self.target = "/SnipLite/v1.2.3"
        self.names = [f"SnipLite-1.2.3-win-x64-setup{suffix}.exe"
                      for suffix in ("", "-enhanced", "-offline", "-enhanced-offline")]
        lines = []
        for name in self.names:
            data = name.encode()
            (self.directory / name).write_bytes(data)
            lines.append(f"{hashlib.sha256(data).hexdigest()}  {name}")
        (self.directory / "SHA256SUMS.txt").write_text("\n".join(lines), encoding="utf-8")
        self.root = {"v0.4.3": {"isdir": 1}}
        self.remote = {}
        self.uploads = []
        self.interrupt = None
        self.enterContext(patch.object(sync, "BLOCK", 16))
        self.enterContext(patch.object(sync, "request", self.api))

    def api(self, method, *, query=None, form=None, chunk=None, hosts=None):
        if method == "list":
            self.assertEqual(query["dir"], self.target)
            return {"list": [dict(server_filename=name, **entry) for name, entry in self.remote.items()]}
        if method == "create" and form["isdir"]:
            self.assertEqual(form["path"], self.target)
            self.assertNotIn(self.tag, self.root)
            self.root[self.tag] = {"isdir": 1}
            return {"path": self.target}
        if method == "locateupload":
            self.assertEqual(query["uploadid"], "test")
            return {"servers": [{"server": "https://example.pcs.baidu.com/"}]}
        if method == "upload":
            self.assertEqual(hosts[0], "example.pcs.baidu.com")
            self.assertEqual(query["partseq"], len(self.parts))
            self.parts.append(chunk)
            return {"md5": hashlib.md5(chunk).hexdigest()}
        folder, name = form["path"].rsplit("/", 1)
        self.assertEqual(folder, self.target)
        self.assertNotIn(name, self.remote)
        self.assertEqual(form["rtype"], 0)
        blocks = json.loads(form["block_list"])
        if method == "precreate":
            if name == self.interrupt:
                raise sync.SyncError("interrupted")
            self.parts = []
            return {"uploadid": "test", "block_list": list(range(len(blocks)))}
        self.assertEqual(method, "create")
        self.assertEqual(blocks, [hashlib.md5(part).hexdigest() for part in self.parts])
        data = b"".join(self.parts)
        self.assertEqual(data, (self.directory / name).read_bytes())
        self.uploads.append(name)
        self.remote[name] = {"isdir": 0, "size": len(data), "md5": hashlib.md5(data).hexdigest()}
        return {}

    def publish(self):
        sync.publish(self.tag, self.directory, self.root)

    def test_resume_and_rerun(self):
        self.interrupt = self.names[1]
        with self.assertRaisesRegex(sync.SyncError, "interrupted"):
            self.publish()
        self.assertEqual(self.uploads, self.names[:1])
        self.interrupt = None
        self.remote["notes.txt"] = {"isdir": 0}
        self.publish()
        self.publish()
        self.assertEqual(self.uploads, self.names + ["SHA256SUMS.txt"])
        self.assertIn("notes.txt", self.remote)
        self.assertIn("v0.4.3", self.root)

    def test_conflict_stops_before_writing(self):
        self.root[self.tag] = {"isdir": 1}
        self.remote[self.names[-1]] = {"isdir": 0, "size": 1, "md5": "different"}
        with self.assertRaisesRegex(sync.SyncError, "overwrite"):
            self.publish()
        self.assertEqual(self.uploads, [])

    def test_masked_md5_requires_full_hash_match(self):
        name = self.names[0]
        data = (self.directory / name).read_bytes()
        self.root[self.tag] = {"isdir": 1}
        self.remote[name] = {"isdir": 0, "size": len(data), "md5": "masked"}
        with patch.object(sync, "download_digest", return_value=hashlib.sha256(b"other").digest()), \
             self.assertRaisesRegex(sync.SyncError, "SHA-256 mismatch"):
            self.publish()
        self.assertEqual(self.uploads, [])
        with patch.object(sync, "download_digest", return_value=hashlib.sha256(data).digest()):
            self.publish()
        self.assertEqual(self.uploads, self.names[1:] + ["SHA256SUMS.txt"])

    def test_invalid_release_does_not_create_directory(self):
        (self.directory / self.names[-1]).write_bytes(b"corrupted")
        with self.assertRaisesRegex(sync.SyncError, "checksum"):
            self.publish()
        self.assertNotIn(self.tag, self.root)

    def test_read_only(self):
        with patch.object(sys, "argv", ["sync_baidu.py", "--check"]), \
             patch.dict(sync.os.environ, BAIDUAPIKEY="dummy", BAIDU_ACCESS_TOKEN=""), \
             patch.object(sync, "request", return_value={"list": []}) as request:
            sync.main()
            request.assert_called_once_with("list", query={"dir": "/SnipLite", "start": 0, "limit": 100})


if __name__ == "__main__":
    unittest.main()
