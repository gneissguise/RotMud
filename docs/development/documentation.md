# Documentation Style

**Status:** Reference. Rules for `docs/`, `README.md`, `ROADMAP.md`, and
`CHANGELOG.md`. Checked against the repository on 2026-11-04.

The documentation set has one job: let a reader find a fact, trust it, and use
it. Everything below serves that.

## 1. Open with a status line

Every page in `docs/` starts with a title and a status line:

```markdown
# Area File Specification

**Status:** Reference. Describes the format read by `AreaLoader`. Checked
against the port on 2026-11-04.
```

Use `Reference`, `Operator guide`, `Design contract`, or `Living document`, then
one sentence saying what the page covers, then the date it was last checked.
Update the date when you verify the page, not when you touch it.

## 2. Short paragraphs, then a table or an example

Aim for three to five lines per paragraph, then switch medium. The pattern that
reads best:

1. One sentence saying what the thing is.
2. One sentence saying why it exists or what it refuses.
3. A table, a snippet, or a transcript showing it.

If a paragraph runs past six lines, it is usually two facts and a rule. Split it.

## 3. Show, then tell

Every page carries at least one example. Use the medium that matches the claim:

| Claim | Example |
| --- | --- |
| A command's behaviour | A game transcript, ANSI stripped, prefixed `>` |
| A file format | A fenced fragment of the real file |
| A bit encoding | A letter-to-bit table with one worked value |
| An API or a type | A short C# snippet from the real code |
| A session feature | A REPL transcript with the prompts |

Transcripts are copied from a real run. Do not invent output. If you clean ANSI
codes or room numbers, say so under the transcript.

## 4. Plain punctuation

- No em dashes or en dashes. Use a comma, colon, semicolon, parentheses, or a
  full stop.
- No bold for emphasis in body text. Bold belongs to labels, table headers, and
  status lines.
- Curly quotes and apostrophes are fine only when quoting player-visible text.
- Arrows (`->`) and `...` are fine where the code already uses them.

## 5. Voice

- Second person for instructions: "Run the task, then read the boot line."
- Present tense for behaviour: "A mobile answers nine times in sixteen."
- Past tense only for a decision that changed the code: "The port moved the
  sanctuary bit into `shielded_by`."
- Name the source when a rule comes from C: `(fight.c:3112)`. Cite the C#
  type when a rule comes from the port: `CombatMath`.
- Say "the port" for this codebase and "the source" or "ROT 1.4" for `ROT1_4Src/`.

## 6. Structure

- One topic per page. If a page needs more than about 400 lines or eight `##`
  sections, split it and add the new files to [the index](../README.md).
- Number sections when order matters (`## 3. Pulse schedule`), and leave them
  unnumbered when it does not.
- Link the first mention of another page; do not repeat its content. One page
  owns each fact: `protocol/websocket.md` owns the wire, `reference/commands.md`
  owns dispatch, `reference/ansi-and-prompt.md` owns colour and prompts.

## 7. Keeping documents true

A documentation change travels with the code change that makes it true.

- A feature change updates the page, `ROADMAP.md`, and `CHANGELOG.md` together.
- `ROADMAP.md` holds the plan. When a milestone closes, check the box rather
  than narrating the history.
- `CHANGELOG.md` holds the log: `Added`, `Changed`, `Removed`, `Fixed`, and
  `Security` under the current provisional version, one heading per category,
  newest first, each bullet prefixed `YYYY-MM-DD:`.
- A decision that supersedes an earlier one gets a new entry. Never edit the old
  one into agreement.

## 8. Before you commit

- Every relative link resolves, and every anchor names a heading that exists.
- Every constant, key, command word, and path you quoted still exists in the
  code. `DocumentationTests` checks the links and the dashes for you.
- No page still says "Phase N", "not implemented yet", or "Deferred" without a
  current reason.
- The page opens with a status line whose date is today.
