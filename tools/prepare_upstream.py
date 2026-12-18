"""Prepare a local proposal. Only clean merges with unchanged workflows may be pushed."""
import os
from pathlib import Path
import subprocess


def git(*args):
    return subprocess.check_output(['git', *args], text=True).strip()


def prepare(base, upstream, branch):
    if git('merge-base', base, upstream) == upstream:
        return 'current', 'Upstream is already included.'
    remote = 'refs/remotes/origin/' + branch
    prior = git('for-each-ref', '--format=%(refname)', remote).splitlines()
    git('switch', '-c', branch, remote if remote in prior else base)
    for ref in (base, upstream):
        result = subprocess.run(['git', 'merge', '--no-edit', ref])
        if result.returncode:
            paths = git('diff', '--name-only', '--diff-filter=U')
            if not paths:
                result.check_returncode()
            git('merge', '--abort')
            return 'blocked', f'Merge conflict while incorporating {ref}:\n\n{paths}'
    workflows = git('diff', '--name-only', base, 'HEAD', '--', '.github/workflows')
    if workflows:
        return 'blocked', 'Workflow changes require a maintainer push:\n\n' + workflows
    return 'ready', 'Clean proposal ready for classification.'


if __name__ == '__main__':
    base = git('rev-parse', 'origin/' + os.environ['DEFAULT_BRANCH'])
    upstream = git('rev-parse', 'upstream/master')
    state, message = prepare(base, upstream, os.environ['SYNC_BRANCH'])
    print(message)
    with Path(os.environ['GITHUB_OUTPUT']).open('a', encoding='utf-8') as out:
        print(f'base={base}\nupstream={upstream}\nstate={state}', file=out)
    with Path(os.environ['GITHUB_STEP_SUMMARY']).open('a', encoding='utf-8') as summary:
        print(f'Fork `{base}` and upstream `{upstream}`\n\n{message}', file=summary)
        if state == 'blocked':
            print('\nManual review required. No proposal was pushed. Resolve against the current fork and preserve upstream ancestry.', file=summary)
    if state == 'blocked':
        print('::error::Upstream needs manual resolution. See the run summary for commits and files.')
        raise SystemExit(1)
