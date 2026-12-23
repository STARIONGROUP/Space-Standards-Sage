# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Tests for check_no_standards_text.py. Run from the repository root: pytest .github/scripts

This file is checked like any other, so the sentences the check must find are put together here and
never written out.
"""

import subprocess

import check_no_standards_text as checker
import pytest

MODAL = 'sha' + 'll'
REQUIREMENT = f'The teapot {MODAL} be filled before the guests arrive'


def lines(text, made_up_words=()):
    return [line for line, _ in checker.find_in_text(text, made_up_words)]


@pytest.mark.parametrize('text', [
    REQUIREMENT,
    REQUIREMENT.upper(),
    f'var text = "{REQUIREMENT}.";',
    f'{{"text": "{REQUIREMENT}"}}',
    f'| 5.2.1a | {REQUIREMENT} | A |',
    f'a. {REQUIREMENT}.',
    f'The\u00a0teapot\u00a0{MODAL}\u00a0be\u00a0filled\u00a0on\u2011site',
    f'<w:t>The teapot</w:t><w:t> {MODAL} </w:t><w:t>be filled before noon</w:t>',
    f'{{"text": "The teapot {MODAL}\\nbe filled before noon"}}',
    f'The teapot {MODAL}:\n1.\thold water,\n2.\tpour tea.',
    'The supplier ' + 'should fill the teapot before noon',
    'The customer ' + 'may ask for a second teapot',
])
def test_requirement_is_found(text):
    assert lines(text) == [1]


def test_requirement_wrapped_over_comment_lines_is_found_at_its_first_line():
    text = f'// Tea.\n//\n// The teapot {MODAL}\n// be filled before\n// the guests arrive.\n'

    assert lines(text) == [3]


def test_windows_line_ends_give_the_same_line():
    assert lines(f'one\r\n\r\n{REQUIREMENT}\r\n') == [3]


def test_every_requirement_is_reported():
    assert lines(f'{REQUIREMENT}.\n{REQUIREMENT}.\n') == [1, 2]


@pytest.mark.parametrize('text', [
    'The teapot is filled before the guests arrive.',
    f'A "{MODAL}" statement is a requirement of the standard.',
    f'It {MODAL} pass.',
    f'The {MODAL}ow water is not deep enough for a boat.',
    'You should run the tests before opening a pull request.',
    f'Words before.\n\n{MODAL}\n\nWords after a blank line are another sentence.',
])
def test_ordinary_text_passes(text):
    assert lines(text) == []


def test_made_up_word_marks_a_synthetic_requirement():
    text = f'The Gizmo {MODAL} be filled before noon.'

    assert lines(text) == [1]
    assert lines(text, ['gizmo']) == []


def test_made_up_word_covers_its_own_sentence_only():
    assert lines(f'The gizmo {MODAL} be filled before noon. {REQUIREMENT}.', ['gizmo']) == [1]


def test_known_phrase_is_found_over_a_line_end():
    assert lines('Published by the\nESA Requirements and' + '\nStandards Division') == [2]


def test_finding_does_not_repeat_the_text():
    assert all('teapot' not in reason for _, reason in checker.find_in_text(REQUIREMENT))


def test_utf_16_is_read_and_binary_is_not():
    assert checker.decode(REQUIREMENT.encode('utf-16')) == REQUIREMENT
    assert checker.decode(b'PK\x03\x04\x00\x00') is None


@pytest.fixture
def repository(tmp_path):
    root = tmp_path / 'repository'
    root.mkdir()
    subprocess.run(['git', 'init', '--quiet'], cwd=root, check=True)
    exceptions = tmp_path / 'exceptions.toml'
    exceptions.write_text('made_up_words = ["gizmo"]\n', encoding='utf-8')
    return root, exceptions


def run(repository):
    root, exceptions = repository
    return checker.main(['--root', str(root), '--exceptions', str(exceptions)])


def test_new_file_is_checked_before_it_is_committed(repository, capsys):
    (repository[0] / 'notes.md').write_text(f'# Notes\n\n{REQUIREMENT}\n', encoding='utf-8')

    assert run(repository) == 1
    assert 'notes.md:3:' in capsys.readouterr().err


def test_ignored_file_is_not_checked(repository):
    (repository[0] / '.gitignore').write_text('notes.md\n', encoding='utf-8')
    (repository[0] / 'notes.md').write_text(REQUIREMENT, encoding='utf-8')

    assert run(repository) == 0


def test_document_format_fails_whatever_it_holds(repository, capsys):
    (repository[0] / 'export.XLSX').write_bytes(b'')

    assert run(repository) == 1
    assert 'export.XLSX' in capsys.readouterr().err


def test_excepted_file_passes_until_it_is_gone(repository, capsys):
    root, exceptions = repository
    exceptions.write_text('[[files]]\npath = "terms.txt"\nreason = "Terms."\n', encoding='utf-8')
    (root / 'terms.txt').write_text(REQUIREMENT, encoding='utf-8')
    assert run(repository) == 0

    (root / 'terms.txt').unlink()
    assert run(repository) == 1
    assert 'not in the repository' in capsys.readouterr().err


def test_exception_without_a_reason_is_refused(repository):
    repository[1].write_text('[[files]]\npath = "terms.txt"\n', encoding='utf-8')

    with pytest.raises(ValueError, match='states no reason'):
        run(repository)
