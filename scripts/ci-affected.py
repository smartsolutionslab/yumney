#!/usr/bin/env python3
"""
Decides which backend projects CI has to build and test.

A project is *affected* when it changed or when a project it references
(transitively) changed. Test projects that are affected become the CI
matrix, grouped per module so a full run stays at a handful of jobs;
the Integration test project runs whenever any src project is
affected. The affected src projects are also the only assemblies the
coverage gate may judge: every test project that references them runs,
so their coverage is complete, while an unaffected assembly that is
merely loaded by one of those test projects shows partial coverage. Changes to repo-wide build inputs (props, global.json, the
solution file, CI itself) mark everything as affected.

Without a base revision (push, workflow_call, manual runs) the full set
is selected, so deploy pipelines keep building everything.

Writes GitHub Actions outputs when GITHUB_OUTPUT is set, and prints a
summary to stdout.

Usage: ci-affected.py [--base <sha>] [--head <sha>] [--working-tree]
"""

from __future__ import annotations

import argparse
import json
import os
import posixpath
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

SOLUTION = Path("Yumney.slnx")
INTEGRATION_PROJECT = "tests/Yumney.Integration.Tests/Yumney.Integration.Tests.csproj"

# Changes to these paths can affect every project, so they select everything.
GLOBAL_TRIGGERS = (
    "Directory.Packages.props",
    "Directory.Build.props",
    "Directory.Build.targets",
    "global.json",
    "nuget.config",
    "coverlet.runsettings",
    "Yumney.slnx",
    ".github/workflows/ci.yml",
    "scripts/check-coverage-thresholds.py",
    "scripts/ci-affected.py",
)


def run_git(*arguments: str) -> str:
    result = subprocess.run(["git", *arguments], check=True, capture_output=True, text=True)
    return result.stdout


def solution_projects() -> list[str]:
    text = SOLUTION.read_text(encoding="utf-8")
    paths = re.findall(r'<Project Path="([^"]+\.csproj)"', text)
    return sorted({path.replace("\\", "/") for path in paths})


def project_references(project: str) -> list[str]:
    """Return project paths (repo-relative, forward slashes) this project references."""
    root = ET.parse(project).getroot()
    base_dir = posixpath.dirname(project)
    references = []
    for element in root.iter("ProjectReference"):
        include = element.get("Include", "").replace("\\", "/")
        references.append(posixpath.normpath(posixpath.join(base_dir, include)))
    return references


def changed_files(base: str, head: str, working_tree: bool = False) -> list[str]:
    output = run_git("diff", "--name-only", f"{base}...{head}")
    if working_tree:
        # Local runs (/verify): uncommitted and untracked files count as changed too.
        output += run_git("diff", "--name-only", "HEAD")
        output += run_git("ls-files", "--others", "--exclude-standard")
    return sorted({line.strip() for line in output.splitlines() if line.strip()})


def owning_project(file_path: str, projects: set[str]) -> str | None:
    """Nearest solution project whose folder contains the file."""
    directory = posixpath.dirname(file_path)
    while directory:
        for project in projects:
            if posixpath.dirname(project) == directory:
                return project
        directory = posixpath.dirname(directory)
    return None


def is_test_project(project: str) -> bool:
    """Test projects live under tests/ and are named *.Tests; helpers like TestBuilders are not."""
    return project.startswith("tests/") and Path(project).stem.endswith(".Tests")


def test_group(project: str) -> str:
    """Matrix group for a test project: its module (Yumney.<Module>.*), with cross-cutting suites in Platform."""
    module = Path(project).stem.split(".")[1]
    return "Platform" if module in ("Architecture", "Gateway", "Mcp") else module


def is_global(files: list[str]) -> bool:
    return any(file in GLOBAL_TRIGGERS or file.startswith(".github/workflows/") for file in files)


def reverse_closure(seeds: set[str], dependents: dict[str, set[str]]) -> set[str]:
    affected = set(seeds)
    frontier = list(seeds)
    while frontier:
        current = frontier.pop()
        for dependent in dependents.get(current, set()):
            if dependent not in affected:
                affected.add(dependent)
                frontier.append(dependent)
    return affected


def select(base: str, head: str, working_tree: bool = False) -> dict[str, object]:
    projects = solution_projects()
    project_set = set(projects)

    dependents: dict[str, set[str]] = {}
    for project in projects:
        for reference in project_references(project):
            if reference in project_set:
                dependents.setdefault(reference, set()).add(project)

    if not base:
        affected = set(projects)
        reason = "full run (no base revision)"
        frontend_affected = True
        changed_csharp = "ALL"
        full_run = True
    else:
        files = changed_files(base, head, working_tree)
        frontend_affected = any(file.startswith("client/") for file in files) or is_global(files)
        changed_csharp = " ".join(file for file in files if file.endswith(".cs") and Path(file).exists())
        full_run = is_global(files)
        if full_run:
            affected = set(projects)
            reason = "global build input changed"
            changed_csharp = "ALL"
        else:
            seeds = set()
            for file in files:
                owner = owning_project(file, project_set)
                if owner:
                    seeds.add(owner)
            affected = reverse_closure(seeds, dependents)
            reason = f"{len(files)} changed file(s), {len(seeds)} directly changed project(s)"

    test_projects = sorted(
        project for project in affected
        if is_test_project(project) and project != INTEGRATION_PROJECT
    )
    groups: dict[str, list[str]] = {}
    for project in test_projects:
        groups.setdefault(test_group(project), []).append(project)
    matrix = [{"name": name, "projects": " ".join(paths)} for name, paths in sorted(groups.items())]
    run_integration = INTEGRATION_PROJECT in affected or any(p.startswith("src/") for p in affected)
    coverage_assemblies = "ALL" if full_run else " ".join(
        sorted(Path(project).stem for project in affected if project.startswith("src/"))
    )

    return {
        "reason": reason,
        "backend_matrix": matrix,
        "backend_affected": bool(affected),
        "run_integration": run_integration,
        "frontend_affected": frontend_affected,
        "changed_csharp": changed_csharp,
        "coverage_assemblies": coverage_assemblies,
        "affected_projects": sorted(affected),
    }


def write_outputs(result: dict[str, object]) -> None:
    output_path = os.environ.get("GITHUB_OUTPUT")
    values = {
        "backend_matrix": json.dumps(result["backend_matrix"]),
        "backend_has_tests": "true" if result["backend_matrix"] else "false",
        "backend_affected": "true" if result["backend_affected"] else "false",
        "run_integration": "true" if result["run_integration"] else "false",
        "frontend_affected": "true" if result["frontend_affected"] else "false",
        "changed_csharp": str(result["changed_csharp"]),
        "coverage_assemblies": str(result["coverage_assemblies"]),
    }
    if output_path:
        with open(output_path, "a", encoding="utf-8") as handle:
            for key, value in values.items():
                handle.write(f"{key}={value}\n")
    for key, value in values.items():
        print(f"{key}={value}")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="")
    parser.add_argument("--head", default="HEAD")
    parser.add_argument(
        "--working-tree",
        action="store_true",
        help="also treat uncommitted and untracked files as changed (local runs)",
    )
    arguments = parser.parse_args()

    result = select(arguments.base, arguments.head, arguments.working_tree)
    print(f"reason: {result['reason']}")
    print(f"affected projects: {len(result['affected_projects'])}")
    write_outputs(result)
    return 0


if __name__ == "__main__":
    sys.exit(main())
