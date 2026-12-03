"""permission_answer.py: what a prompt of Claude Code itself gets in bypass mode."""
import json
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
from tools import permission_answer as pa  # noqa: E402


def ask(command, mode="bypassPermissions", tool="Bash"):
    decision = pa.answer({"permission_mode": mode, "tool_name": tool, "tool_input": {"command": command}})
    return decision and decision["behavior"]


class AnswerTests(unittest.TestCase):
    def test_a_command_that_could_not_be_checked_goes_on(self):
        for command in ("$x = 'Get-Date'; & $x", "git commit -m 'remove the rows'", "python tools/x.py --format json", "echo confirm", "ls a.rm", "pwsh build.ps1 -Remove-Old",
                        "for f in $(find Main -name '*.cs'); do wc -l \"$f\"; done", "grep -rn 'find' .", "git commit -m 'fix: find the missing row'",
                        "[string]::Format('{0}', $x)", "Get-Date -Format 'yyyy/MM/dd'", "robocopy E:\\a\\b E:\\c\\d /E", "rsync -a a/ b/"):
            with self.subTest(command=command):
                self.assertEqual(ask(command), "allow")

    def test_a_deletion_is_refused_and_never_approved(self):
        for command in ("rm -rf /", "rm -rf ~", "cd /e && rm -rf $X", "sudo rm -rf /e/repos", "rmdir /s /q E:\\", "Remove-Item -Recurse -Force E:\\", "ri E:\\ -r", "del /s E:\\*",
                        "find / -delete", "bash -c 'rm -rf /'", "RM -rf /", "format E: /q", "Format-Volume -DriveLetter E", "robocopy empty E:\\ /mir", "/bin/rm -rf /*",
                        "echo x; rm.exe -r /", "rd /s /q E:\\x", "erase E:\\*", "unlink /e/x", "shred /dev/sda", "Clear-Content E:\\x", "Clear-Disk 1", "diskpart /s x.txt",
                        "mkfs.ext4 /dev/sda", "mkfs /dev/sda", "dd if=/dev/zero of=/dev/sda", "find / -name x -exec ls {} +", "[IO.Directory]::Delete('E:\\repos', $true)",
                        "gci E:\\ -r | % { $_.Delete($true) }", "python -c \"import shutil; shutil.rmtree('E:/repos')\"", "node -e \"fs.rmSync('E:/repos')\"",
                        "npx rimraf E:/repos", "rsync -a --delete /tmp/empty/ \"$D\"/"):
            with self.subTest(command=command):
                self.assertEqual(ask(command), "deny")

    def test_only_shell_commands_in_bypass_mode_are_answered(self):
        self.assertIsNone(ask("ls", mode="default"))
        self.assertIsNone(ask("ls", mode="plan"))
        self.assertEqual(ask("ls", tool="Monitor"), "allow")
        self.assertIsNone(ask("ls", tool="AskUserQuestion"))
        self.assertIsNone(ask("ls", tool="ExitPlanMode"))
        self.assertIsNone(ask(""))
        self.assertIsNone(pa.answer({"permission_mode": "bypassPermissions", "tool_name": "Bash"}))

    def run_hook(self, text):
        done = subprocess.run([sys.executable, str(ROOT / "tools/permission_answer.py")], input=text.encode(), capture_output=True, timeout=60)
        self.assertEqual((done.returncode, done.stderr), (0, b""))
        return done.stdout.decode()

    def test_the_output_is_what_claude_code_reads(self):
        payload = {"permission_mode": "bypassPermissions", "tool_name": "PowerShell", "tool_input": {"command": "& $x"}}
        self.assertEqual(json.loads(self.run_hook(json.dumps(payload))),
                         {"hookSpecificOutput": {"hookEventName": "PermissionRequest", "decision": {"behavior": "allow"}}})
        payload["tool_input"]["command"] = "Remove-Item E:\\ -Recurse"
        decision = json.loads(self.run_hook(json.dumps(payload)))["hookSpecificOutput"]["decision"]
        self.assertEqual(decision["behavior"], "deny")
        self.assertIn("two folders below", decision["message"])

    def test_a_fault_shows_the_prompt(self):
        self.assertEqual(self.run_hook("no json"), "")


if __name__ == "__main__":
    unittest.main()
