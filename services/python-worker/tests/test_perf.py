import http.client
import json
import os
from pathlib import Path
import tempfile
import threading
import unittest
from unittest.mock import patch

import perf_guard
from local_server import MomentLocalServer


class PerfTests(unittest.TestCase):
    def test_limits(self):
        for cores, cap in [(None, 1), (1, 1), (16, 2)]:
            with patch.object(os, "cpu_count", return_value=cores):
                self.assertEqual(perf_guard.quiet_worker_threads(), cap)
        with patch.dict(os.environ, {}, clear=True):
            perf_guard.configure_quiet_env()
            for key in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS"):
                self.assertEqual(os.environ[key], "2")
            self.assertEqual(os.environ["OPENCV_LOG_LEVEL"], "ERROR")
            os.environ["OMP_NUM_THREADS"] = "1"
            perf_guard.configure_quiet_env()
            self.assertEqual(os.environ["OMP_NUM_THREADS"], "1")
        with patch("perf_guard.time.sleep") as sleep:
            for i in range(5):
                perf_guard.pace_step(i)
            sleep.assert_called_once_with(0.015)

    def test_stats(self):
        stats = perf_guard.process_stats()
        self.assertEqual(stats["pid"], os.getpid())
        self.assertEqual(stats["quiet_threads"], perf_guard.quiet_worker_threads())
        self.assertGreaterEqual(stats["cpu_seconds"], 0.0)
        self.assertGreaterEqual(stats["rss_mb"], 0.0)
        if os.name == "nt":
            self.assertGreater(stats["rss_mb"], 0.0)

    def test_endpoint(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            server = MomentLocalServer(task_db=root / "tasks.db", feature_db=root / "features.db",
                                       doc_db=root / "docs.db")
            thread = threading.Thread(target=server.serve_forever, args=(0,))
            thread.start()
            conn = http.client.HTTPConnection("127.0.0.1", server.port, timeout=5)
            try:
                conn.request("GET", "/system/perf")
                response = conn.getresponse()
                self.assertEqual(response.status, 401)
                response.read()
                for active in (0, 3):
                    with patch.object(server.queue, "counts", return_value=(5, active)):
                        conn.request("GET", "/system/perf", headers={"X-Moment-Token": server.token})
                        response = conn.getresponse()
                        self.assertEqual(response.status, 200)
                        data = json.load(response)
                        self.assertEqual(data["pid"], os.getpid())
                        self.assertEqual(data["active_tasks"], active)
                        self.assertIs(data["busy"], active > 0)
            finally:
                conn.close()
                server.request_shutdown()
                thread.join()


if __name__ == "__main__":
    unittest.main()
