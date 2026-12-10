"""Render the Obsidian roadmap and offline Russian progress panel."""

import argparse
from collections import Counter
import html
import json
import os
from pathlib import Path
import re
import sys
from urllib.parse import quote


VAULT = Path(__file__).resolve().parents[1] / "knowledge"
SOURCE = VAULT / "01 Roadmap/Status.json"
ROADMAP = VAULT / "01 Roadmap/Roadmap.md"
PANEL = VAULT / "00 Dashboard/Панель прогресса.html"
STATES = {
    "Not started": ("Не начато", "#6b7280", "pending"),
    "In progress": ("В работе", "#2563eb", "active"),
    "Implemented": ("Реализовано", "#1d4ed8", "implemented"),
    "Testing": ("Тестирование", "#a16207", "testing"),
    "Verified": ("Проверено", "#15803d", "verified"),
    "Blocked": ("Заблокировано", "#c2410c", "blocked"),
    "Failed": ("Ошибка", "#b91c1c", "failed"),
    "Not required": ("Не требуется", "#64748b", "unneeded"),
    "Deferred": ("Отложено", "#7e22ce", "deferred"),
}
AGGREGATE_PRIORITY = ("Failed", "Testing", "In progress", "Blocked", "Implemented")


def check(condition, message):
    if not condition:
        raise ValueError(message)


def validate(data):
    check(data["schemaVersion"] == 1, "Unsupported status schema")
    check([stage["id"] for stage in data["stages"]] == list(range(11)), "Expected stages 0–10")
    check([case["id"] for case in data["acceptance"]] == list(range(1, 25)), "Expected acceptance cases 1–24")
    for collection in ("modules", "tasks", "issues"):
        ids = [row["id"] for row in data[collection]]
        check(len(ids) == len(set(ids)), f"Duplicate ID in {collection}")
        check(all(re.fullmatch(r"[a-zA-Z0-9-]+", item) for item in ids), f"Invalid ID in {collection}")

    stages = {row["id"] for row in data["stages"]}
    modules = {row["id"] for row in data["modules"]}
    tasks = {row["id"] for row in data["tasks"]}
    issues = {row["id"] for row in data["issues"]}
    for stage in data["stages"]:
        check(all(prerequisite in stages and prerequisite < stage["id"] for prerequisite in stage["depends"]),
              f"Invalid dependency for stage {stage['id']}")
        check(any(task["stage"] == stage["id"] for task in data["tasks"]), f"Empty stage {stage['id']}")
    for module in data["modules"]:
        check(set(module["depends"]) <= modules - {module["id"]}, f"Invalid dependency for {module['id']}")
        check(any(module["id"] in task["modules"] for task in data["tasks"]), f"No task for {module['id']}")
        validate_note("03 Modules/" + module["en"] + ".md")
    for task in data["tasks"]:
        check(task["stage"] in stages, f"Invalid stage for {task['id']}")
        check(set(task["issues"]) <= issues, f"Unknown issue for {task['id']}")
        check(set(task["modules"]) <= modules, f"Unknown module for {task['id']}")
    for issue in data["issues"]:
        check(set(issue["modules"]) <= modules, f"Unknown module for {issue['id']}")
        validate_note(issue["note"])
    for record in data["tasks"] + data["acceptance"]:
        check(record["state"] in STATES, f"Unknown state for {record['id']}")
        check(record["state"] != "Verified" or record["evidence"], f"Missing evidence for {record['id']}")
        for note in record["evidence"]:
            validate_note(note)
    if data["stableBuild"] is not None:
        validate_note(data["stableBuild"]["evidence"])


def validate_note(note):
    path = (VAULT / note).resolve()
    check(path.is_relative_to(VAULT) and path.suffix == ".md" and path.is_file(), f"Missing note {note}")


def summary_state(rows):
    states = {row["state"] for row in rows}
    for state in AGGREGATE_PRIORITY:
        if state in states:
            return state
    if "Verified" in states:
        return "In progress" if states & {"Not started", "Deferred"} else "Verified"
    if "Not started" in states:
        return "Not started"
    return "Deferred" if "Deferred" in states else "Not required"


def wiki(note, label=None):
    target = Path(note).with_suffix("").as_posix()
    return "[[" + target + ("|" + label if label else "") + "]]"


def md_cell(value):
    return str(value).replace("|", r"\|").replace("\n", " ")


def md_links(notes):
    return ", ".join(wiki(note) for note in notes) or "—"


def html_text(value):
    return html.escape(str(value), quote=True)


def html_link(path, text):
    relative = Path(os.path.relpath(VAULT / path, PANEL.parent)).as_posix()
    return f'<a href="{quote(relative)}">{html_text(text)}</a>'


def html_links(notes):
    return ", ".join(html_link(note, Path(note).stem) for note in notes) or "—"


def badge(state):
    translated, _, css_class = STATES[state]
    return f'<span class="badge {css_class}">{translated}</span>'


def mermaid(nodes, direction):
    lines = ["```mermaid", f"flowchart {direction}"]
    for node, label, state, _ in nodes:
        css_class = STATES[state][2]
        lines.append(f'  {node}["{label}"]:::{css_class}')
    for node, _, _, depends in nodes:
        lines.extend(f"  {prerequisite} --> {node}" for prerequisite in depends)
    for _, color, css_class in STATES.values():
        lines.append(f"  classDef {css_class} fill:{color},stroke:{color},color:#fff")
    lines.append("```")
    return lines


def markdown(data, stage_tasks, module_tasks):
    modules = {module["id"]: module for module in data["modules"]}
    issues = {issue["id"]: issue for issue in data["issues"]}
    stable = data["stableBuild"]
    stable_text = f'{stable["version"]} ([{stable["tag"]} evidence]({quote("../" + stable["evidence"])}))' if stable else "None"
    lines = [
        "# Technical roadmap", "",
        "Generated from [Status.json](Status.json). Edit the source and run `python scripts/generate-roadmap.py` from the repository root.", "",
        f"Status date **{data['asOf']}**. Latest stable build **{stable_text}**.",
        "See [[Release History]] for artifact and tagging criteria.", "",
        "## Stages", "",
    ]
    lines += mermaid([
        (f's{stage["id"]}', f'{stage["id"]}. {stage["en"]}', summary_state(stage_tasks[stage["id"]]),
         [f"s{prerequisite}" for prerequisite in stage["depends"]])
        for stage in data["stages"]
    ], "LR")
    lines += ["", "## Modules", "", "An arrow points from a prerequisite to the module that uses it.", ""]
    lines += mermaid([
        ("m_" + module["id"].replace("-", "_"), module["en"], summary_state(module_tasks[module["id"]]),
         ["m_" + prerequisite.replace("-", "_") for prerequisite in module["depends"]])
        for module in data["modules"]
    ], "TB")
    lines += ["", "| Module | Roll-up | Prerequisites |", "| --- | --- | --- |"]
    for module in data["modules"]:
        prerequisites = ", ".join(wiki("03 Modules/" + modules[key]["en"]) for key in module["depends"]) or "—"
        lines.append(f'| {wiki("03 Modules/" + module["en"])} | {summary_state(module_tasks[module["id"]])} | {prerequisites} |')

    lines += ["", "## Work and evidence", ""]
    for stage in data["stages"]:
        rows = stage_tasks[stage["id"]]
        lines += [
            f'### {stage["id"]}. {stage["en"]}', "",
            f'**{summary_state(rows)}**', "",
            "| Task | State | Modules | Result or next check | Evidence and defects |",
            "| --- | --- | --- | --- | --- |",
        ]
        for row in rows:
            affected = [wiki("03 Modules/" + modules[key]["en"]) for key in row["modules"]]
            notes = row["evidence"] + [issues[key]["note"] for key in row["issues"]]
            lines.append(f'| {row["id"]} {md_cell(row["en"])} | {row["state"]} | {", ".join(affected) or "—"} | {md_cell(row["result"])} | {md_links(list(dict.fromkeys(notes)))} |')
        lines.append("")

    lines += ["## Defects and blockers", "", "| ID | Finding | Affected modules | Cause and current disposition |", "| --- | --- | --- | --- |"]
    for issue in data["issues"]:
        affected = ", ".join(wiki("03 Modules/" + modules[key]["en"]) for key in issue["modules"])
        issue_link = md_cell(wiki(issue["note"], issue["id"]))
        lines.append(f'| {issue_link} | {md_cell(issue["en"])} | {affected or "—"} | {md_cell(issue["result"])} |')

    lines += ["", "## Acceptance results", "", "| Case | Scenario | State | Observation | Evidence |", "| --- | --- | --- | --- | --- |"]
    for case in data["acceptance"]:
        lines.append(f'| {case["id"]:02} | {md_cell(case["en"])} | {case["state"]} | {md_cell(case["result"])} | {md_links(case["evidence"])} |')

    lines += ["", "## Status legend", "", "| State | Meaning | Color |", "| --- | --- | --- |"]
    for state, meaning in (
        ("Not started", "Work has not begun"),
        ("In progress", "Work is underway"),
        ("Implemented", "Code or artifacts exist, pending scenario evidence"),
        ("Testing", "A test run or evidence collection is underway"),
        ("Verified", "The stated scenario was observed and evidence is linked"),
        ("Blocked", "An identified prerequisite prevents progress"),
        ("Failed", "An attempted check failed and remains open"),
        ("Not required", "The task is explicitly outside this scope"),
        ("Deferred", "Work is intentionally scheduled after the current scope"),
    ):
        lines.append(f"| {state} | {meaning} | `{STATES[state][1]}` |")
    lines += ["", "Stage and module roll-ups surface open failures, testing, active work, blockers or implementation before verified subsets. The task and acceptance rows define the actual scope of evidence.", ""]
    return "\n".join(lines)


PANEL_STYLE = """
  :root { color-scheme: light; font-family: system-ui, sans-serif; color: #172635; background: #edf2f6 }
  * { box-sizing: border-box }
  body { margin: 0 }
  main { width: min(1120px, calc(100% - 32px)); margin: 0 auto; padding: 32px 0 64px }
  header { padding: clamp(24px, 5vw, 48px); background: #142a42; color: #fff; border-radius: 20px }
  header h1 { margin: 0 0 12px; font-size: clamp(2rem, 5vw, 3.25rem); letter-spacing: -.04em }
  header p { color: #e2ecf6; margin: 8px 0 }
  header a { color: #e2ecf6 }
  nav { display: flex; flex-wrap: wrap; gap: .75rem 1.5rem; margin-top: 20px }
  h2 { margin: 2rem 0 1rem; letter-spacing: -.02em }
  a { color: #174e7a; overflow-wrap: anywhere }
  a:focus-visible, summary:focus-visible { outline: 3px solid #176a9b; outline-offset: 3px }
  .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(205px, 1fr)); gap: 12px; margin: 16px 0 }
  .metric, details, .card, .table-panel { background: white; border: 1px solid #c9d7e3; border-radius: 14px }
  .metric { padding: 16px }
  .metric strong { display: block; font-size: 1.65rem; margin-bottom: 4px }
  .badge { display: inline-block; font-size: .82rem; padding: .24rem .55rem; border-radius: 9px; color: #fff; white-space: nowrap; font-weight: 650 }
  .legend { display: flex; gap: .5rem; flex-wrap: wrap }
  details { margin: 10px 0; overflow: hidden }
  summary { padding: 14px 16px; cursor: pointer; font-weight: 650 }
  summary span { margin-right: .55rem }
  summary small { color: #486176; font-weight: normal }
  .details-body { padding: 0 16px 12px }
  .depends { color: #486176; font-size: .9rem; margin: 4px 0 12px }
  .rows { display: grid; margin: 0; padding: 0; list-style: none }
  .row { display: grid; grid-template-columns: 2fr 9.5rem 3fr; gap: 12px; padding: 12px 0; border-top: 1px solid #dfe7ee; overflow-wrap: anywhere }
  .row > div small { display: block; margin-top: 4px; color: #486176 }
  .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 12px }
  .card { padding: 12px 16px }
  .card p { margin: 5px 0 0 }
  .table-panel { padding: 0 16px }
  .table-panel .row:first-child { border-top: 0 }
  @media (max-width: 700px) {
    .row { grid-template-columns: 1fr; gap: 5px }
    main { padding-top: 16px }
  }
"""


def russian_panel(data, stage_tasks, module_tasks):
    modules = {module["id"]: module for module in data["modules"]}
    issues = {issue["id"]: issue for issue in data["issues"]}
    stable = data["stableBuild"]
    stable_label = html_text(stable["version"]) if stable else "Пока нет"
    counts = Counter(task["state"] for task in data["tasks"])
    acceptance = Counter(case["state"] for case in data["acceptance"])
    color_styles = "\n".join(f"  .{css_class} {{ background: {color} }}" for _, color, css_class in STATES.values())
    lines = [
        "<!doctype html>", '<html lang="ru">', "<head>", '<meta charset="utf-8">',
        '<meta name="viewport" content="width=device-width, initial-scale=1">',
        "<title>Universal Display · Панель прогресса</title>",
        "<style>", PANEL_STYLE, color_styles, "</style>", "</head>", "<body>", "<main>",
        '<header><h1>Панель прогресса</h1>',
        f'<p>Universal Display · {html_text(data["asOf"])}</p>',
        f'<p>Состояние из {html_link("01 Roadmap/Status.json", "Status.json")}. {html_link("01 Roadmap/Roadmap.md", "Техническая дорожная карта")}</p>',
        '<nav aria-label="Разделы"><a href="#stages">Этапы</a><a href="#modules">Модули</a><a href="#issues">Ошибки и ограничения</a><a href="#acceptance">Приёмка</a></nav></header>',
        '<div class="summary">',
        f'<div class="metric"><strong>{counts["Verified"]} из {len(data["tasks"])}</strong>Задач проверено</div>',
        f'<div class="metric"><strong>{acceptance["Verified"]} из {len(data["acceptance"])}</strong>Сценариев приёмки проверено</div>',
        f'<div class="metric"><strong>{stable_label}</strong>Стабильная сборка</div></div>',
        '<div class="legend" aria-label="Статусы">' + " ".join(badge(state) for state in STATES) + "</div>",
        '<section id="stages"><h2>Этапы разработки</h2>',
    ]
    for stage in data["stages"]:
        tasks = stage_tasks[stage["id"]]
        verified = sum(task["state"] == "Verified" for task in tasks)
        open_attribute = " open" if stage["id"] in (0, 1) else ""
        deps = ", ".join(f'<a href="#stage-{key}">{key}. {html_text(data["stages"][key]["ru"])}</a>' for key in stage["depends"])
        lines.append(f'<details id="stage-{stage["id"]}"{open_attribute}><summary><span>{stage["id"]}. {html_text(stage["ru"])}</span>{badge(summary_state(tasks))}<small>{verified}/{len(tasks)} проверено</small></summary><div class="details-body">')
        if deps:
            lines.append(f'<p class="depends">Зависит от {deps}</p>')
        lines.append('<ul class="rows">')
        for task in tasks:
            affected = ", ".join(f'<a href="#module-{key}">{html_text(modules[key]["ru"])}</a>' for key in task["modules"])
            notes = task["evidence"] + [issues[key]["note"] for key in task["issues"]]
            title = f'<strong>{html_text(task["ru"])}</strong>'
            if affected:
                title += f'<small>{affected}</small>'
            evidence = f'<small>Документы · {html_links(list(dict.fromkeys(notes)))}</small>' if notes else ""
            lines.append(f'<li class="row"><div>{title}</div><div>{badge(task["state"])}</div><div>{html_text(task["result_ru"])}{evidence}</div></li>')
        lines.append("</ul></div></details>")

    lines.append('</section><section id="modules"><h2>Модули</h2><div class="cards">')
    for module in data["modules"]:
        linked = html_link("03 Modules/" + module["en"] + ".md", module["ru"])
        depends = ", ".join(f'<a href="#module-{key}">{html_text(modules[key]["ru"])}</a>' for key in module["depends"])
        dependencies = f'<p class="depends">Зависит от {depends}</p>' if depends else ""
        lines.append(f'<article class="card" id="module-{module["id"]}"><strong>{linked}</strong><p>{badge(summary_state(module_tasks[module["id"]]))}</p>{dependencies}</article>')

    lines.append('</div></section><section id="issues"><h2>Ошибки и ограничения</h2><div class="cards">')
    for issue in data["issues"]:
        link = html_link(issue["note"], issue["id"])
        affected = ", ".join(f'<a href="#module-{key}">{html_text(modules[key]["ru"])}</a>' for key in issue["modules"])
        lines.append(f'<article class="card"><strong>{link} · {html_text(issue["ru"])}</strong><p>{html_text(issue["result_ru"])}</p><p class="depends">{affected}</p></article>')

    lines.append('</div></section><section id="acceptance"><h2>Практическая приёмка</h2><ol class="rows table-panel">')
    for case in data["acceptance"]:
        evidence = f'<small>Документы · {html_links(case["evidence"])}</small>' if case["evidence"] else ""
        lines.append(f'<li class="row"><div><strong>{case["id"]:02} · {html_text(case["ru"])}</strong></div><div>{badge(case["state"])}</div><div>{html_text(case["result_ru"])}{evidence}</div></li>')
    lines += ["</ol></section>", "</main>", "</body>", "</html>", ""]
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Fail if generated views differ from the status source.")
    args = parser.parse_args()
    data = json.loads(SOURCE.read_text(encoding="utf-8-sig"))
    validate(data)
    stage_tasks = {stage["id"]: [row for row in data["tasks"] if row["stage"] == stage["id"]] for stage in data["stages"]}
    module_tasks = {module["id"]: [row for row in data["tasks"] if module["id"] in row["modules"]] for module in data["modules"]}
    outputs = {ROADMAP: markdown(data, stage_tasks, module_tasks), PANEL: russian_panel(data, stage_tasks, module_tasks)}
    for path, content in outputs.items():
        if args.check:
            if not path.is_file() or path.read_text(encoding="utf-8") != content:
                raise ValueError(f"{path.name} is stale. Run python scripts/generate-roadmap.py.")
        else:
            path.write_text(content, encoding="utf-8", newline="\n")
    message = "Validated" if args.check else "Generated"
    print(f"{message} two roadmap views for {len(stage_tasks)} stages, {len(module_tasks)} modules, "
          f"{len(data['tasks'])} work items and {len(data['acceptance'])} acceptance cases.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError) as error:
        print(error, file=sys.stderr)
        sys.exit(1)
