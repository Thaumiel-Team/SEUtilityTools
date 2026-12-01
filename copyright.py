import os
import re

CS_NOTICE_TEMPLATE = """\
// -----------------------------------------------------------------------
// <copyright file="{filename}" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------
"""

AXAML_NOTICE_TEMPLATE = """\
<!--
<copyright file="{filename}" company="Thaumiel Team">
Copyright (c) Thaumiel Team. All rights reserved.
Licensed under the GNU General Public License v3.0 (GPL-3.0).
</copyright>
-->
"""

NOTICE_TEMPLATES = {
    ".cs": CS_NOTICE_TEMPLATE,
    ".axaml": AXAML_NOTICE_TEMPLATE,
}

LICENSE_LINE = "Licensed under the GNU General Public License v3.0 (GPL-3.0)."

EXCLUDED_DIRS = {"obj"}
EXCLUDED_FILES = {"AssemblyInfo.cs"}

IGNORE_PATTERN = re.compile(r"\[.*PythonIgnore(Attribute)?.*\]")

COPYRIGHT_FILE_PATTERN = re.compile(r'(<copyright\b[^>]*?\bfile=")([^"]*)(")', re.IGNORECASE)

COPYRIGHT_LICENSE_PATTERN = re.compile(r"(?m)^([ \t]*(?://[ \t]*)?)Licensed under the .*?$")


def read_file(file_path: str) -> tuple[str, bool]:
    with open(file_path, "rb") as f:
        raw = f.read()

    has_bom = raw.startswith(b"\xef\xbb\xbf")
    content = raw.decode("utf-8-sig" if has_bom else "utf-8")
    return content, has_bom


def write_file(file_path: str, content: str, has_bom: bool) -> None:
    data = content.encode("utf-8")
    if has_bom:
        data = b"\xef\xbb\xbf" + data

    with open(file_path, "wb") as f:
        f.write(data)


def should_ignore_file(content: str) -> bool:
    return bool(IGNORE_PATTERN.search(content))

def already_has_notice(content: str) -> bool:
    return "<copyright" in content

def update_notice_filename(content: str, filename: str) -> str:
    return COPYRIGHT_FILE_PATTERN.sub(lambda match: f"{match.group(1)}{filename}{match.group(3)}", content, count=1)

def update_notice_license(content: str) -> str:
    return COPYRIGHT_LICENSE_PATTERN.sub(lambda match: f"{match.group(1)}{LICENSE_LINE}", content, count=1)

def insert_notice(content: str, notice: str) -> str:
    if content.startswith("<?xml"):
        newline = content.find("\n")
        if newline != -1:
            return content[: newline + 1] + notice + "\n" + content[newline + 1 :]

    return notice + "\n" + content

def add_notice(file_path: str, template: str) -> None:
    filename = os.path.basename(file_path)

    content, has_bom = read_file(file_path)

    if should_ignore_file(content):
        print(f"[IGNORED]  Found [PythonIgnore]: {file_path}")
        return

    if already_has_notice(content):
        updated_content = update_notice_license(update_notice_filename(content, filename))

        if updated_content == content:
            print(f"[SKIPPED]  Already has notice: {file_path}")
            return

        write_file(file_path, updated_content, has_bom)

        print(f"[UPDATED]  Notice normalized ('{filename}', GPL-3.0): {file_path}")
        return

    notice = template.format(filename=filename)
    write_file(file_path, insert_notice(content, notice), has_bom)

    print(f"[ADDED]    Notice added to: {file_path}")

def process_directory(root_dir: str) -> None:
    for dirpath, dirnames, filenames in os.walk(root_dir):
        dirnames[:] = [d for d in dirnames if d not in EXCLUDED_DIRS]

        for filename in filenames:
            extension = os.path.splitext(filename)[1].lower()
            template = NOTICE_TEMPLATES.get(extension)
            if template is None:
                continue

            if filename in EXCLUDED_FILES:
                print(f"[SKIPPED]  Excluded file: {filename}")
                continue

            file_path = os.path.join(dirpath, filename)
            add_notice(file_path, template)

if __name__ == "__main__":
    import sys

    if len(sys.argv) < 2:
        print("Usage: python copyright.py <directory>")
        sys.exit(1)

    target_dir = sys.argv[1]

    if not os.path.isdir(target_dir):
        print(f"Error: '{target_dir}' is not a valid directory.")
        sys.exit(1)

    print(f"Processing directory: {target_dir}\n")
    process_directory(target_dir)
    print("\nDone.")