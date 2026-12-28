"""Run python3 auto-deploy.py install as ubuntu on the Best Secret EC2 host."""
import json
import os
from pathlib import Path
import subprocess
import sys
from urllib.request import urlopen

ROOT = Path("/opt/best-secret")
STATE = ROOT / ".git/bestsecret-deployed"
REPO = "https://github.com/nicatrahimov/best-secret.git"
API = "https://api.github.com/repos/nicatrahimov/best-secret/actions/runs"
WORKFLOWS = {".github/workflows/backend.yml", ".github/workflows/e2e.yml"}
NAME = "bestsecret-deploy"
SERVICE = """[Unit]
Description=Deploy tested Best Secret master
After=network-online.target docker.service
Wants=network-online.target docker.service

[Service]
Type=oneshot
User=ubuntu
WorkingDirectory=/opt/best-secret
Environment=GIT_TERMINAL_PROMPT=0
ExecStart=/usr/bin/python3 -I -u /usr/local/bin/bestsecret-deploy run
TimeoutStartSec=45min
"""
TIMER = """[Unit]
Description=Check Best Secret on GitHub every two minutes

[Timer]
OnActiveSec=10s
OnUnitInactiveSec=2min
AccuracySec=10s

[Install]
WantedBy=timers.target
"""


def run(*args):
    subprocess.run(args, check=True)


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


def passed(sha):
    url = f"{API}?branch=master&event=push&head_sha={sha}&per_page=100"
    with urlopen(url, timeout=20) as response:
        runs = json.load(response)["workflow_runs"]
    latest = {}
    for item in runs:
        path = item["path"]
        if (path in WORKFLOWS and item["head_sha"] == sha and item["event"] == "push"
                and item["head_branch"] == "master" and item["id"] > latest.get(path, {}).get("id", 0)):
            latest[path] = item
    return all(latest.get(path, {}).get("conclusion") == "success" for path in WORKFLOWS)


def compose(*args):
    run("sudo", "-n", "docker", "compose", "--env-file", "deploy/.env",
        "-f", "deploy/docker-compose.yml", *args)


def check_checkout():
    if git("branch", "--show-current") != "master" or git("status", "--porcelain"):
        sys.exit("Expected a clean master checkout. No changes made.")
    if not (ROOT / "deploy/.env").is_file():
        sys.exit("Missing deploy/.env")


def tip():
    return git("ls-remote", "--exit-code", REPO, "refs/heads/master").split()[0]


def deploy():
    check_checkout()
    sha = tip()
    previous = STATE.read_text().strip()
    if sha == previous == git("rev-parse", "HEAD"):
        print("Already deployed", sha)
        return
    if not passed(sha):
        print("Waiting for successful backend and e2e checks", sha)
        return
    run("git", "fetch", "--no-tags", REPO, "refs/heads/master")
    if git("rev-parse", "FETCH_HEAD") != sha:
        return
    git("merge-base", "--is-ancestor", "HEAD", sha)
    git("merge-base", "--is-ancestor", previous, sha)
    run("git", "merge", "--ff-only", sha)
    compose("config", "--quiet")
    compose("build", "api")
    compose("build", "web")
    if tip() != sha or not passed(sha):
        print("Release changed during build. Skipping restart.")
        return
    check_checkout()
    if git("rev-parse", "HEAD") != sha:
        sys.exit("Checkout changed during build")
    compose("up", "-d", "--no-build", "--wait", "--wait-timeout", "180")
    # Rebind Caddyfile when Git replaces its inode.
    if git("diff", "--name-only", previous, sha, "--", "deploy/Caddyfile"):
        compose("up", "-d", "--no-deps", "--force-recreate", "--wait", "caddy")
    compose("exec", "-T", "api", "curl", "-fsS", "--max-time", "10", "http://127.0.0.1:8080/api/health")
    pending = STATE.with_suffix(".tmp")
    pending.write_text(sha)
    pending.replace(STATE)
    print("Deployed", sha)


def install():
    check_checkout()
    compose("config", "--quiet")
    if not STATE.exists():
        # Bootstrap only from the verified running release.
        sha = git("rev-parse", "HEAD")
        if sha != "94bcd57d9307805f76e81e0878c2b2d1b270c47b":
            sys.exit("Expected the initial running release 94bcd57")
        compose("exec", "-T", "api", "curl", "-fsS", "http://127.0.0.1:8080/api/health")
        STATE.write_text(sha)
    run("sudo", "install", "-m", "0644", str(Path(__file__).resolve()), "/usr/local/bin/" + NAME)
    for suffix, data in [(".service", SERVICE), (".timer", TIMER)]:
        subprocess.run(["sudo", "tee", "/etc/systemd/system/" + NAME + suffix],
                       input=data, text=True, stdout=subprocess.DEVNULL, check=True)
    run("sudo", "systemctl", "daemon-reload")
    run("sudo", "systemctl", "enable", "--now", NAME + ".timer")
    run("sudo", "systemctl", "start", NAME + ".service")
    run("sudo", "systemctl", "list-timers", NAME + ".timer")


if __name__ == "__main__":
    os.chdir(ROOT)
    if sys.argv[1:] == ["install"]:
        install()
    elif sys.argv[1:] == ["run"]:
        deploy()
    else:
        sys.exit("Usage: python3 auto-deploy.py install")
