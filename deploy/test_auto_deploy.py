import runpy
import subprocess
import unittest
from unittest.mock import Mock, patch
from pathlib import Path

deploy = runpy.run_path(str(Path(__file__).with_name("auto-deploy.py")))["deploy"]


class DeployTests(unittest.TestCase):
    def setUp(self):
        self.state = Mock()
        self.state.read_text.return_value = "old"
        self.compose = Mock()
        self.tip = Mock(return_value="new")
        self.passed = Mock(return_value=True)
        self.git = Mock(return_value="new")
        patcher = patch.dict(deploy.__globals__, STATE=self.state, compose=self.compose,
                             git=self.git, run=Mock(), tip=self.tip, passed=self.passed, check_checkout=Mock())
        patcher.start()
        self.addCleanup(patcher.stop)

    def test_unchanged(self):
        self.tip.return_value = self.git.return_value = "old"
        deploy()
        self.passed.assert_not_called()
        self.compose.assert_not_called()

    def test_pending_or_failed_checks(self):
        self.passed.return_value = False
        deploy()
        self.compose.assert_not_called()

    def test_superseded(self):
        self.tip.side_effect = ["new", "newer"]
        deploy()
        self.assertFalse(any(c.args[0] == "up" for c in self.compose.call_args_list))
        self.state.with_suffix.assert_not_called()

    def test_failed_start_will_retry(self):
        self.compose.side_effect = [None, None, None, subprocess.CalledProcessError(1, "up")]
        with self.assertRaises(subprocess.CalledProcessError):
            deploy()
        self.state.with_suffix.assert_not_called()

    def test_success(self):
        deploy()
        self.assertEqual([c.args[:2] for c in self.compose.call_args_list][1:3],
                         [("build", "api"), ("build", "web")])
        self.assertEqual(self.compose.call_args.args[0], "exec")
        self.state.with_suffix.return_value.replace.assert_called_once_with(self.state)


if __name__ == "__main__":
    unittest.main()
