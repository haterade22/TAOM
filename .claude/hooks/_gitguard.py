"""The answer of block-dangerous-git.sh and block-broad-git-add.sh, which no longer ask a person.

Usage: <python> _gitguard.py danger|add <seconds left> < the hook payload (JSON)

Each hook finds in Bash that a command may hold a gated git call, and this file answers for it: `{}` or a note beside the
tool result (the command runs), or a deny whose reason Claude reads. An `ask` stood a whole session still until somebody
came, and the maintainer approved every one unread (docs/features/git-guard.md).

danger: before a call that discards work it saves an undo point, a commit that no ref names, then lets the call run. Git
keeps such a commit, and all that it reaches, for two weeks. It denies where it cannot save, cannot tell which repository
is meant, or where the checkout is shared and its changes may be another session's.
add: it denies a broad `git add` or `commit -a` only in a shared checkout with changes, and names the paths elsewhere.
"""
import collections
import datetime
import json
import os
import re
import shlex
import shutil
import subprocess
import sys
import tempfile
import time

sys.dont_write_bytecode = True               # no __pycache__ folder inside .claude/hooks
import _shellwords as sw  # noqa: E402

MAX_BYTES = 200 * 1024 * 1024
LISTED = 20
LOG = "taom-undo.log"
IDENT = "taom undo point <undo@localhost>"
ADDS = {"add", "add-tracked"}
ZERO_ID = re.compile(r"0{40}(0{24})?")
# A redirection as one word, its target included, or the operator alone, with the target in the next word.
REDIRECTION = re.compile(r"(?:\d|\*)?(?:&>>?|>>?[&|]?|<{1,3}&?)(.*)")
# NAME=value at the start of a word; a name that a loop, a read or a += sets; a PowerShell assignment.
ASSIGN = re.compile(r"(?:^|(?<=[\s;&|({]))([A-Za-z_]\w*)=(\"[^\"\n]*\"|'[^'\n]*'|[^\s;&|)]*)")
SET_ELSEWHERE = re.compile(r"\b(?:for|read(?:\s+-\w+)*)\s+([A-Za-z_]\w*)|([A-Za-z_]\w*)\+=")
PS_ASSIGN = re.compile(r"(?m)(?:^|;)\s*\$(\w+)\s*=\s*([^\r\n;]+)")
# The folder is not what the reader makes of it: a cd without a target or with `-`, a cd only when another failed, and a
# function, which runs where it is called.
LOST_CD = re.compile(r"(?im)(?:^|[;&|({\s])(?:cd|chdir|sl|set-location|pushd|push-location)\s*(?:$|[;&|)]|-(?:\s|$|[;&|)]))"
                     r"|\|\|\s*(?:cd|pushd)\b|\w\s*\(\s*\)\s*\{|(?:^|[;&|\s])function\s+\w")
OTHER_REPO = re.compile(r"\bGIT_(?:DIR|WORK_TREE|COMMON_DIR)'?\s*=")
QUOTED = re.compile(r'"((?:[^"\\]|\\.)*)"')
SUBSTITUTION = re.compile(r"\$\(([^()]*)\)|`([^`]*)`")
MAKES_STASH = re.compile(r"\bstash\b(?!\s+(?:list|show|pop|apply|drop|clear|branch)\b)")


class Failed(Exception):
    """git itself failed; the text is its message."""


class Refuse(Exception):
    """The command must not run as it is; the text tells Claude why and what to do."""


class Git:
    def __init__(self, seconds):
        self.end = time.monotonic() + seconds
        self.env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
        self.env["GIT_OPTIONAL_LOCKS"] = "0"

    def run(self, top, *args, index=None, text=None):
        """(exit code, stdout without its last newline, the last lines of stderr)"""
        left = self.end - time.monotonic()
        if left <= 0:
            raise TimeoutError("time ran out")
        env = dict(self.env, GIT_INDEX_FILE=index) if index else self.env
        done = subprocess.run(["git", "-c", "core.safecrlf=false", "-c", "advice.addEmbeddedRepo=false", "-C", top, *args],
                              env=env, input=(text or "").encode("utf-8", "replace"), capture_output=True,
                              timeout=left)
        errors = done.stderr.decode("utf-8", "replace").strip().splitlines()
        return done.returncode, done.stdout.decode("utf-8", "surrogateescape").rstrip("\n"), " | ".join(errors[-4:])

    def out(self, top, *args, **more):
        code, text, error = self.run(top, *args, **more)
        if code:
            raise Failed(f"git {args[0]} failed in {top}: {error}")
        return text

    def top(self, folder):
        """The work tree that holds an existing folder, or None."""
        code, text, _ = self.run(folder, "rev-parse", "--show-toplevel")
        return text if code == 0 and text else None

    def common(self, top):
        return self.out(top, "rev-parse", "--path-format=absolute", "--git-common-dir")

    def shared(self, top):
        """A main work tree that more than one session can work in: the project's own, or one with linked worktrees."""
        common = self.common(top)
        if not same(self.out(top, "rev-parse", "--absolute-git-dir"), common):
            return False
        project = os.environ.get("CLAUDE_PROJECT_DIR") or ""
        if os.path.isdir(project):
            code, theirs, _ = self.run(project, "rev-parse", "--path-format=absolute", "--git-common-dir")
            if code == 0 and same(theirs, common):
                return True
        linked = os.path.join(common, "worktrees")
        return os.path.isdir(linked) and bool(os.listdir(linked))

    def changes(self, top, *paths):
        """[(status, path)] of the work tree; an untracked repository inside it ends in a slash."""
        fields = self.out(top, "status", "--porcelain=v1", "-z", "--untracked-files=all", "--", *paths).split("\0")
        rows, i = [], 0
        while i < len(fields) and fields[i]:
            rows.append((fields[i][:2], fields[i][3:]))
            i += 2 if set(fields[i][:2]) & set("RC") else 1        # a rename names its old path in the next field
        return rows


def same(a, b):
    return os.path.normcase(os.path.normpath(a)) == os.path.normcase(os.path.normpath(b))


def abbreviates(word, *options):
    """word names one of the long options the way git reads a prefix (four characters at least)."""
    head = word.split("=", 1)[0]
    return len(head) >= 4 and any(o.startswith(head) for o in options)


def short(words, letters):
    return any(not w.startswith("--") and w.startswith("-") and set(w[1:]) & set(letters) for w in words)


def without_redirections(words):
    kept, i = [], 0
    while i < len(words):
        redirection = REDIRECTION.fullmatch(words[i])
        if redirection:
            i += 1 if redirection.group(1) else 2
        elif (words[i].isdigit() or words[i] == "*") and i + 1 < len(words) and re.match(r"[<>]|&>", words[i + 1]):
            i += 1
        else:
            kept.append(words[i])
            i += 1
    return kept


def classify(words):
    """(kind, its paths or names) of a git call without its global options; (None, []) when it is not gated.

    discard: changes of the work tree go (paths only where the verb takes them). wipe: the same, nested repositories
    included. pick: a checkout without --, which switches a branch or discards a path. worktree, refs, stash: what their
    names say. ignored: no undo point can hold what it deletes. add, add-tracked: a broad staging."""
    words = without_redirections(words)
    if not words:
        return None, []
    verb, args = words[0], words[1:]
    split = args.index("--") if "--" in args else len(args)
    flags = [a for a in args[:split] if a.startswith("-") and a != "-"]
    plain = [a for a in args[:split] if not a.startswith("-") or a == "-"] + args[split + 1:]
    force = short(flags, "f") or any(abbreviates(f, "--force") for f in flags)
    dry = short(flags, "n") or any(abbreviates(f, "--dry-run") for f in flags)
    if verb == "reset":
        return ("discard" if any(abbreviates(f, "--hard") for f in flags) else None), []
    if verb == "clean":
        cut = [f if f.startswith("--") else f.split("e", 1)[0] for f in flags]       # -e takes the rest of its word as a pattern
        twice = sum(f.count("f") for f in cut if not f.startswith("--")) + sum(abbreviates(f, "--force") for f in cut) > 1
        if not (short(cut, "f") or any(abbreviates(f, "--force") for f in cut)) or short(cut, "n") or any(abbreviates(f, "--dry-run") for f in cut):
            return None, []
        return ("ignored" if short(cut, "xX") else "wipe" if twice else "discard"), []
    if verb == "switch":
        return ("discard" if force or any(abbreviates(f, "--discard-changes") for f in flags) else None), []
    if verb == "checkout":
        if force or any(abbreviates(f, "--pathspec-from-file") for f in flags):
            return "discard", []
        if split < len(args):
            return ("discard", args[split + 1:]) if args[split + 1:] else (None, [])
        makes = short(flags, "bBtd") or any(abbreviates(f, "--orphan", "--detach", "--track") for f in flags)
        return ("pick", plain) if plain and not makes else (None, [])
    if verb == "restore":
        letters = [f.split("s", 1)[0] for f in flags if not f.startswith("--")]      # -s takes the rest of its word as the source
        staged = short(letters, "S") or any(abbreviates(f, "--staged") for f in flags)
        tree = short(letters, "W") or any(abbreviates(f, "--worktree") for f in flags)
        return (None, []) if staged and not tree else ("discard", plain)
    if verb == "rm":
        return ("discard", plain) if force and not dry and not any(abbreviates(f, "--cached") for f in flags) else (None, [])
    if verb == "branch":
        delete = short(flags, "dD") or any(abbreviates(f, "--delete") for f in flags)
        return ("refs", []) if delete and (force or short(flags, "D")) else (None, [])
    if verb == "worktree":
        return ("worktree", plain[1:]) if plain[:1] == ["remove"] and force else (None, [])
    if verb == "stash":
        return ("stash", []) if plain[:1] in (["drop"], ["clear"]) else (None, [])
    if verb == "update-ref":
        if "--stdin" in flags:
            return "ignored", []
        return ("refs", plain) if "-d" in flags or any(ZERO_ID.fullmatch(p) for p in plain) else (None, [])
    if verb in ("reflog", "prune", "gc", "repack"):
        loses = (verb == "reflog" and plain[:1] in (["expire"], ["delete"]) or verb == "prune"
                 or verb == "gc" and any(f.startswith("--pru") and "=" in f and not f.endswith("=never") for f in flags)
                 or verb == "repack" and short(flags, "a") and short(flags, "d"))
        return ("ignored" if loses and not dry else None), []
    if verb == "add" and not dry:
        if short(flags, "A") or any(abbreviates(f, "--all") for f in flags):
            return "add", plain
        if short(flags, "u") or any(abbreviates(f, "--update") for f in flags):
            return "add-tracked", plain
        return ("add", plain) if any(p in (".", "./", ":/") for p in plain) else (None, [])
    if verb == "commit" and (any(f == "--all" for f in flags) or any(re.fullmatch(r"-[a-zA-Z]*a[a-zA-Z]*", f) for f in flags)):
        return "add-tracked", []
    return None, []


def without_globals(args):
    """(words from the subcommand on, the -C folders, whether --git-dir or --work-tree names another repository)"""
    folders, other, i = [], False, 0
    while i < len(args) and args[i].startswith("-"):
        if args[i] == "-C" and i + 1 < len(args):
            folders.append(args[i + 1])
        other = other or args[i].startswith(("--git-dir", "--work-tree"))
        i += 2 if args[i] in sw.GIT_OPTS_WITH_VALUE else 1
    return args[i:], folders, other


def literal_values(text, raw, tool):
    """{NAME: value} of the variables this command sets once, to a plain word."""
    found = collections.defaultdict(set)
    for name, value in ASSIGN.findall(text):
        found[name].add(value.strip("\"'"))
    if tool == "PowerShell":
        for name, value in PS_ASSIGN.findall(raw):
            found[name].add(value.strip().strip("\"'").replace("\\", "/"))
    for names in SET_ELSEWHERE.findall(text):
        found[names[0] or names[1]].add("$")
    values = {name: next(iter(v)) for name, v in found.items() if len(v) == 1}
    for _ in range(5):
        values = {name: fill(value, values) for name, value in values.items()}
    return {name: value for name, value in values.items() if sw.SAFE.fullmatch(value)}


def fill(text, values):
    return re.sub(r"\$(?:\{(\w+)\}|(\w+))", lambda m: values.get(m.group(1) or m.group(2), m.group(0)), text)


def kinds_in(lines):
    """The gated calls among command lines, as {kind: how many}."""
    kinds = collections.Counter()
    for line in lines:
        try:
            words = shlex.split(line)
        except ValueError:
            words = line.split()
        if words and words[0] == "git":
            kind = classify(without_globals(words[1:])[0])[0]
            if kind:
                kinds[kind] += 1
    return kinds


def real_folder(path):
    """A folder as this Python opens it: Git Bash's own roots (/tmp) have a Windows path that only cygpath knows. None when unknown."""
    if os.name != "nt" or not path.startswith("/") or path.startswith("//"):
        return path
    try:
        done = subprocess.run(["cygpath", "-m", path], capture_output=True, text=True, timeout=5)
    except (OSError, subprocess.SubprocessError):
        return None
    return done.stdout.strip() or None if done.returncode == 0 else None


def read_calls(cmd, tool, cwd):
    """([(kind, paths or names, folder or None)], the kinds that the reader saw and could not place)"""
    posix = sw.to_posix(cmd, tool)
    mentioned = kinds_in(sw.commands(cmd, tool, blind=True).split("\n"))
    if not mentioned and "git" not in posix:
        return [], set()
    if len(posix) > sw.REPO_SCAN_MAX or posix.count("<<") > sw.HEREDOC_MAX_OPENERS:
        return [], set(mentioned)
    text, bodies = sw.strip_heredocs(posix)
    values = literal_values(text, cmd, tool)
    home = os.path.expanduser("~").replace("\\", "/")
    text = re.sub(r"(^|[\s='\"])~(?=[/\\])", lambda m: m.group(1) + home, fill(text, values))
    try:
        invocations = sw.git_invocations(sw.decode_ansi_c(text), bodies, None, cwd)
    except ValueError:
        return [], set(mentioned)
    astray, elsewhere = bool(LOST_CD.search(text)), bool(OTHER_REPO.search(text))
    calls = []
    for args, folder in invocations:
        words, inside, other = without_globals(args)
        kind, operands = classify(words)
        if not kind:
            continue
        fixed = any(re.match(r"/|[A-Za-z]:", step) for step in inside)
        for step in inside:
            folder = sw.join_dir(folder, step)
        known = folder and not elsewhere and not other and (fixed or not astray) and not re.search(r"[$`*?]", folder)
        calls.append((kind, operands, real_folder(folder) if known else None))
    # Also read, without their folder: a call behind xargs, in `bash <<EOF` and in `env -S`, in what eval, cmd, pwsh or sudo
    # runs, and in a $(...) inside double quotes.
    lines = sw.commands(fill(cmd, values), tool).split("\n")
    seen = kinds_in(lines)
    scripts = [script for script in map(sw._runner_script, lines) if script]
    for quoted in QUOTED.findall(text):
        scripts += [a or b for a, b in SUBSTITUTION.findall(quoted)]
    for script in scripts:
        seen += kinds_in(sw.commands(script, "Bash").split("\n"))
    seen.subtract(kind for kind, _, _ in calls)
    return calls, {kind for kind, n in seen.items() if n > 0}


def write_commit(git, top, tree, parents, message):
    """As an object text, because a command line cannot hold the tips of many branches."""
    stamp = f"{IDENT} {int(time.time())} +0000"
    head = f"tree {tree}\n" + "".join(f"parent {p}\n" for p in dict.fromkeys(parents))
    return git.out(top, "hash-object", "-t", "commit", "-w", "--stdin", text=f"{head}author {stamp}\ncommitter {stamp}\n\n{message}")


def undo_point(git, top, what, command, tips=(), always=False):
    """Save the work tree, the index and the given [(hash, name)] as one commit. Returns its hash, or None when there is nothing to save."""
    rows = git.changes(top)
    if not rows and not tips and not always:
        return None
    nested = [p for _, p in rows if p.endswith("/") or os.path.exists(os.path.join(top, p, ".git"))]
    if nested and what in ("worktree", "wipe"):
        raise Refuse(f"{top} holds other repositories ({', '.join(nested[:3])}), whose files an undo point cannot hold. Move them out first, or "
                     "delete by name what you mean.")
    size = sum(os.path.getsize(os.path.join(top, p)) for _, p in rows if os.path.isfile(os.path.join(top, p)))
    if size > MAX_BYTES:
        raise Refuse(f"{top} holds {size // 1048576} MB of changed and untracked files, too much for an undo point. Commit them, or move or delete them by name first.")
    code, head, _ = git.run(top, "rev-parse", "--verify", "--quiet", "HEAD")
    head = head if code == 0 else None
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        copy = os.path.join(folder, "index")
        real = git.out(top, "rev-parse", "--path-format=absolute", "--git-path", "index")
        if os.path.exists(real):
            shutil.copy2(real, copy)             # with its time: git trusts an entry that is older than the index
        code, staged, _ = git.run(top, "write-tree", index=copy)
        git.out(top, "add", "--all", "--", ".", *(f":(exclude,top,literal){p.rstrip('/')}" for p in nested), index=copy)
        tree = git.out(top, "write-tree", index=copy)
    parents = [head] if head else []
    if code == 0 and staged != tree and (not head or staged != git.out(top, "rev-parse", "HEAD^{tree}")):
        parents.append(write_commit(git, top, staged, parents, "the index\n"))
    parents += [h for h, _ in tips]
    message = f"undo point: {what} in {top}\n\n{command[:2000]}\n\n".replace("\0", "") + "".join(f"{h} {name}\n" for h, name in tips)
    commit = write_commit(git, top, tree, parents, message)
    stamp = datetime.datetime.now().astimezone().isoformat(timespec="seconds")
    with open(os.path.join(git.common(top), LOG), "a", encoding="utf-8", errors="replace") as log:
        log.write(f"{stamp} {commit} {what} {top} | {' '.join(command.split())[:160]}\n")
    return commit


def only_named_files(folder, operands):
    return bool(operands) and all(not re.search(r"[$`*?\[{]|^:", p) and not os.path.isdir(sw.join_dir(folder, p)) for p in operands)


def listed(rows):
    more = f" (+{len(rows) - LISTED} more)" if len(rows) > LISTED else ""
    return ", ".join(p for _, p in rows[:LISTED]) + more


def linked_worktree(git, top, folder, name):
    """The folder that `git worktree remove <name>` removes, or None. As git reads it: the only worktree whose path ends in
    the name, else the path."""
    wanted = sw.native_path(name).replace("\\", "/").rstrip("/").lower()
    paths = [line[9:] for line in git.out(top, "worktree", "list", "--porcelain").splitlines() if line.startswith("worktree ")]
    hits = [p for p in paths if (p.lower() == wanted or p.lower().endswith("/" + wanted)) and os.path.isdir(p)]
    if len(hits) == 1:
        return hits[0]
    path = real_folder(sw.join_dir(folder, name))
    return git.top(path) if path and os.path.isdir(path) else None


def judge_danger(git, calls, unplaced, command, cwd, tool):
    """The notes for Claude. Raises Refuse."""
    notes, done = [], {}

    def save(top, what, **more):
        if not more and top in done:
            return                               # one point holds the tree for every call of this command
        commit = undo_point(git, top, what, command, **more)
        done[top] = commit
        if commit:
            notes.append(f"Undo point {commit[:12]} saved for {top} before this command ran ({what}).")

    gated = [c for c in calls if c[0] not in ADDS]
    if unplaced - ADDS - {"pick"} or any(folder is None for kind, _, folder in gated if kind != "pick"):
        raise Refuse("it holds a git call that discards work, and the hook cannot tell in which repository. Run that call by itself with a literal "
                     "folder: git -C <path> ..., no loop, no xargs, no function, no variable that the same command does not set to a plain path.")
    for kind, operands, folder in gated:
        if kind == "ignored":
            raise Refuse("it deletes what no undo point can hold (ignored files, reflogs or unreachable commits, the undo points among them). Delete "
                         "the files you mean by name; for the rest, ask the maintainer to run it.")
        if folder is None:
            continue                             # a checkout without --, most often of a branch, in a folder nobody can name
        top, certain = git.top(folder) if os.path.isdir(folder) else None, True
        if top is None:
            # This command may make the folder, or its cd may fail, and git then runs in the payload's folder.
            folder, certain = cwd, False
            top = git.top(cwd) if cwd and os.path.isdir(cwd) else None
            if top is None:
                continue
        if kind == "pick":
            if git.run(top, "rev-parse", "--verify", "--quiet", operands[0] + "^{commit}")[0] == 0:
                operands = operands[1:]
            if not operands:
                continue                         # a branch: git refuses the switch when it would lose a change
            kind = "discard"
        rows = git.changes(top) if kind in ("discard", "wipe", "stash") else []
        if rows and certain and (kind != "stash" or MAKES_STASH.search(command)) and git.shared(top) \
                and not (kind == "discard" and only_named_files(folder, operands)):
            raise Refuse(f"{top} is a shared checkout, and its {len(rows)} uncommitted change(s) may belong to another session: {listed(rows)}. "
                         "Name the files that are yours: git checkout -- <file> <file>.")
        if kind in ("discard", "wipe"):
            save(top, kind)
        elif kind == "worktree":
            for name in operands:
                if re.search(r"[$`*?]", name):
                    raise Refuse("name the worktree with a literal path.")
                target = linked_worktree(git, top, folder, name)
                if target:
                    save(target, kind, always=True)
        else:
            wanted = ["refs/heads", "refs/remotes"] + [o for o in operands if o.startswith("refs/")]
            found = git.out(top, "stash", "list", "--format=%H commit %gd") if kind == "stash" else \
                git.out(top, "for-each-ref", "--format=%(objectname) %(objecttype) %(refname)", *wanted)
            tips = [(h, name) for h, what, name in (line.split(" ", 2) for line in found.splitlines()) if what == "commit"]
            save(top, kind, tips=tips)
    if not gated and cwd and os.path.isdir(cwd) and set(kinds_in(sw.commands(command, tool, blind=True).split("\n"))) - ADDS - {"pick"}:
        # Only text: a message, or a script that goes into a file. The undo point costs little and must not refuse here.
        try:
            top = git.top(cwd)
            if top:
                undo_point(git, top, "text", command)
        except (Refuse, Failed, OSError, subprocess.SubprocessError):
            pass
    if notes:
        notes.append("It holds tracked changes, staged content and untracked files, not ignored ones, for about two weeks. One file back: "
                     "git checkout <undo point> -- <path>. Branches and stashes: git show -s <undo point> lists each hash with its name. "
                     f"All of them: {LOG} in the repository's .git folder.")
    return notes


def judge_add(git, calls, unplaced, command, cwd):
    if re.search(r"\bGIT_INDEX_FILE=", command):
        return []                                # a private index: nobody else's staging is touched
    notes = []
    for kind, operands, folder in calls + [(kind, [], None) for kind in sorted(unplaced & ADDS)]:
        if kind not in ADDS:
            continue
        known = folder and os.path.isdir(folder)
        place = folder if known else cwd
        top = git.top(place) if place and os.path.isdir(place) else None
        if top is None:
            continue
        literal = known and not any(re.search(r"[$`{]|^:", o) for o in operands)
        rows = git.changes(top, *([sw.join_dir(place, o) for o in operands] if literal else []))
        if kind == "add-tracked":
            rows = [row for row in rows if row[0] != "??"]
        if rows and git.shared(top):
            raise Refuse(f"{top} is a shared checkout, and a broad git add or commit -a would stage {len(rows)} path(s) there, which may belong to "
                         f"another session: {listed(rows)}. Stage yours by name: git add -- <file> <file>.")
        if rows and known:
            notes.append(f"This stages {len(rows)} path(s) in {top}: {listed(rows)}. Unstage what does not belong to the change.")
    return notes


def main(argv):
    mode, seconds = argv[1], float(argv[2])
    raw = sys.stdin.buffer.read().decode("utf-8", "replace")
    tool, command = sw.read_payload(raw) or ("", "")
    cwd = sw.read_cwd(raw) or os.environ.get("CLAUDE_PROJECT_DIR") or ""
    git, answer = Git(seconds), {}
    try:
        calls, unplaced = read_calls(command, tool, cwd)
        notes = judge_danger(git, calls, unplaced, command, cwd, tool) if mode == "danger" else judge_add(git, calls, unplaced, command, cwd)
        if notes:
            answer = {"additionalContext": "[git guard] " + " ".join(notes)}
    except Refuse as ex:
        answer = {"permissionDecision": "deny", "permissionDecisionReason": f"[git guard] This command did not run: {ex}"}
    except Exception as ex:
        if mode == "danger":
            answer = {"permissionDecision": "deny", "permissionDecisionReason":
                      f"[git guard] This command did not run: no undo point could be made ({ex or type(ex).__name__}). Commit the work first, then "
                      "run the git call by itself with a literal folder."}
    if answer:
        answer = {"hookSpecificOutput": {"hookEventName": "PreToolUse", **answer}}
    sys.stdout.write(json.dumps(answer) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
