# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Fail when the repository holds text of a real standard.

The standards are copyrighted and may not be redistributed, so no file of this repository may hold
their text: not a fixture, not a test, not a document. The check cannot compare with the standards
themselves, because it would need their text. It looks for what gives them away:

- a file in a format the standards and the project baselines come in;
- a sentence shaped like a requirement: one with the modal verb of a requirement, or one that
  recommends to, or permits, a party of a space project;
- a phrase that every published standard carries.

It is a safety net, not a proof: a heading, a definition or a table of a standard passes unseen.

Exceptions are in no_standards_text_exceptions.toml beside this script. A made-up requirement in a
fixture needs no entry there when it uses one of the made-up words listed in that file.

Run from the repository root: python .github/scripts/check_no_standards_text.py
"""

import argparse
import pathlib
import re
import subprocess
import sys
import tomllib

ROOT = pathlib.Path(__file__).resolve().parents[2]
EXCEPTIONS = pathlib.Path(__file__).resolve().with_name('no_standards_text_exceptions.toml')

FORBIDDEN_SUFFIXES = {'.pdf', '.doc', '.docx', '.docm', '.xls', '.xlsx', '.xlsm'}

# Fewer other words than this is a mention of the verb, not a requirement.
MINIMUM_OTHER_WORDS = 4

# Characters that Word and Excel put inside words and between them, each replaced by one character,
# so that a position in the cleaned text is the same position in the file.
CHARACTERS = str.maketrans({
    '\u00a0': ' ', '\u202f': ' ', '\u2007': ' ',
    '\u00ad': '-', '\u2010': '-', '\u2011': '-',
    '\u201c': '"', '\u201d': '"',
})

# What starts a line without being part of the sentence: comment markers, quotes and list bullets.
LINE_START = re.compile(r'(?m)^[ \t]*(?:///?|\#+|\*+|>+|--|[-+])(?=\s)')
XML_TAG = re.compile(r'</?[A-Za-z][^<>\n]*>')
ESCAPED_BREAK = re.compile(r'\\[rnt]')

# The full stop of a list number ("1.") ends no sentence: the list belongs to the words before it.
SENTENCE_END = re.compile(r'(?<!\s\d)(?<!\s\d\d)[.!?;](?=[\s"\'`)]|$)|["|]|\n[ \t]*\n')
WORD = re.compile(r"[A-Za-z][A-Za-z'-]*")

MODAL = re.compile(r'\bshall\b', re.IGNORECASE)
RECOMMENDATION = re.compile(
    r'\b(?:supplier|customer|contractor|project manager)s?\s+(?:should|may|can)\b', re.IGNORECASE)
# Written with \s+, which finds a phrase wrapped over lines and keeps this file from matching itself.
KNOWN_PHRASES = re.compile(
    r'ESA\s+Requirements\s+and\s+Standards\s+(?:Division|Section|Office)'
    r'|ECSS\s+does\s+not\s+provide\s+any\s+warranty\s+whatsoever'
    r'|one\s+of\s+the\s+series\s+of\s+ECSS\s+Standards\s+intended\s+to\s+be\s+applied\s+together',
    re.IGNORECASE)


def blank(match):
    """Replace a match by spaces, keeping its line ends and its length."""
    return re.sub(r'[^\n]', ' ', match.group())


def clean(text):
    """Remove what interrupts a sentence, keeping every character position."""
    text = text.translate(CHARACTERS)
    for pattern in (LINE_START, XML_TAG, ESCAPED_BREAK):
        text = pattern.sub(blank, text)
    return text


def sentences(text):
    """Yield the position and the text of each sentence, wrapped lines joined."""
    start = 0
    for end in SENTENCE_END.finditer(text):
        yield start, text[start:end.start()]
        start = end.end()
    yield start, text[start:]


def is_requirement(sentence):
    """Tell whether a sentence is shaped like a requirement."""
    joined = ' '.join(sentence.split())
    if not (MODAL.search(joined) or RECOMMENDATION.search(joined)):
        return False
    return len(WORD.findall(joined)) - 1 >= MINIMUM_OTHER_WORDS


def find_in_text(text, made_up_words=()):
    """Return the line number and the reason of each finding, never the text itself."""
    text = clean(text.replace('\r\n', '\n'))
    made_up = {word.lower() for word in made_up_words}
    findings = []

    for start, sentence in sentences(text):
        if not is_requirement(sentence):
            continue
        if made_up & {word.lower() for word in WORD.findall(sentence)}:
            continue
        position = start + len(sentence) - len(sentence.lstrip())
        findings.append((text.count('\n', 0, position) + 1, 'a sentence shaped like a requirement'))

    for match in KNOWN_PHRASES.finditer(text):
        findings.append((text.count('\n', 0, match.start()) + 1, 'a phrase of the published standards'))

    return sorted(findings)


def decode(content):
    """Return the text of a file, or None for a binary one."""
    if content.startswith((b'\xff\xfe', b'\xfe\xff')):
        return content.decode('utf-16', errors='replace')
    if b'\0' in content:
        return None
    return content.decode('utf-8-sig', errors='replace')


def load_exceptions(path):
    """Read the made-up words and the excepted files, each of which must state its reason."""
    data = tomllib.loads(path.read_text(encoding='utf-8'))
    files = {}
    for entry in data.get('files', []):
        if not entry.get('reason', '').strip():
            raise ValueError(f'the exception for {entry["path"]} states no reason')
        files[entry['path']] = entry['reason']
    return data.get('made_up_words', []), files


def repository_files(root):
    """List the files Git tracks, and the new ones it does not ignore."""
    output = subprocess.run(
        ['git', 'ls-files', '--cached', '--others', '--exclude-standard', '-z'],
        cwd=root, check=True, capture_output=True).stdout
    return sorted({name for name in output.decode('utf-8').split('\0') if name})


def check(root, names, made_up_words, excepted):
    """Return the problems found in the named files."""
    problems = []
    for name in names:
        path = root / name
        if path.suffix.lower() in FORBIDDEN_SUFFIXES:
            problems.append(f'{name}: a file in a format the standards come in')
            continue
        if name in excepted or not path.is_file():
            continue
        text = decode(path.read_bytes())
        if text is not None:
            problems.extend(f'{name}:{line}: {reason}' for line, reason in find_in_text(text, made_up_words))

    # An exception that outlived its file would silently cover a later file of the same name.
    problems.extend(
        f'{name}: excepted, but not in the repository' for name in sorted(excepted) if name not in names)
    return problems


def main(arguments=None):
    """Check the repository; return 1 when something was found."""
    parser = argparse.ArgumentParser(description='Fail when the repository holds text of a real standard.')
    parser.add_argument('--root', type=pathlib.Path, default=ROOT)
    parser.add_argument('--exceptions', type=pathlib.Path, default=EXCEPTIONS)
    options = parser.parse_args(arguments)

    made_up_words, excepted = load_exceptions(options.exceptions)
    names = repository_files(options.root)
    problems = check(options.root, names, made_up_words, excepted)

    if problems:
        print('\n'.join(problems), file=sys.stderr)
        print(
            '\nNo text of a standard may be committed. Write a fixture with made-up words, or state an '
            f'exception and its reason in {EXCEPTIONS.name}.', file=sys.stderr)
        return 1

    print(f'{len(names)} files checked, no standards text found.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
