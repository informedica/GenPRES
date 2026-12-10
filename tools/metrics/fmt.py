"""The formatting helpers render.py and render_units.py share: numbers, shares, escaping and HTML table rows."""

import datetime as dt
import html


# the words of a rate call or a level call in a note
CALL_TEXT = {"better": "better", "worse": "worse", "holding": "no change", "small": "not enough data"}


def pct(k, n):
    return f"{100 * k / n:.0f}%" if n else ""


def num(x):
    return "" if x is None else f"{x:,}" if isinstance(x, int) else str(x)


def esc(s):
    return html.escape(str(s), quote=True)


def month_name(k):
    return f"{dt.date.fromisoformat(k + '-01'):%b %Y}"


def row_html(r):
    def cell(j, c):
        return f"<th>{esc(c)}</th>" if j == 0 else f"<td>{esc(c)}</td>"

    return "<tr>" + "".join(cell(j, c) for j, c in enumerate(r)) + "</tr>"


def details(summary, head, rows):
    heads = "".join(f"<th>{esc(h)}</th>" for h in head)
    return (
        f'<details><summary>{esc(summary)}</summary><div class="scroll"><table><thead><tr>{heads}</tr></thead>'
        f"<tbody>{''.join(row_html(r) for r in rows)}</tbody></table></div></details>"
    )
