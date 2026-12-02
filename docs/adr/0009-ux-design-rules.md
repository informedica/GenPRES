# ADR-0009: UX Design Rules

**Date**: 2026-09-24

**Status**: Accepted, amended (2026-09-26); § 4 removed; § 5 added (2026-12-02)

**Related Issues**: [#979 — Record the three UX design rules as an ADR](https://github.com/informedica/GenPRES/issues/979)

**Related Discussions**: [#477 — UX design: 3 basic rules](https://github.com/informedica/GenPRES/discussions/477),
[#406 — UI and UX design](https://github.com/informedica/GenPRES/discussions/406)

## Context

GenPRES helps clinicians prescribe medication and nutrition. Its users work under time pressure,
often for patients such as children and neonates, where a small mistake in a dose can cause harm.
How a screen is laid out and how it behaves therefore affects patient safety. A default that is
not safe, a value that is hard to check, or a step that takes the user somewhere unexpected can
lead to a wrong order.

Many people make design choices for GenPRES: developers, the UX designer, the maintainer and
clinical testers. Without shared rules, each screen is designed by its own taste, the screens do
not behave alike, and a disagreement in review cannot be settled except by opinion.

GenPRES needs three things from its design rules:

- **A ranking.** Safety, speed and freedom for the user often pull in different directions. The
  rules must say which one wins, so that the choice is the same on every screen.
- **A common reference.** An implementation plan must be able to say which rule a design choice
  serves, and a reviewer must be able to point at a rule instead of arguing from taste.
- **Principles for the situations that come up again and again.** The rules alone are general.
  Some questions recur on almost every screen: what a notification offers, when the user may type,
  what the menu shows, what happens to unfinished work. These are answered once, each tied to the
  rule it serves, so that a plan or review can cite them by number.

These rules are recorded as an ADR because they decide how the whole interface is built. Changing
one of them later means rebuilding screens, not editing a page.

## Decision

### 1. The three rules, in rank order

1. **Safe by default.** The interface always offers a safe default the user can take. The user
   may deviate; deviating is an explicit act that moves away from the default.
2. **Efficient.** The user reaches a goal with as few actions as possible. Where a smart
   or quick choice exists, the interface shows it or makes it possible. This may not violate
   rule 1.
3. **The UX follows the user, not the other way around.** The user has as much control as
   possible over the path taken to a goal. This may not violate rules 1 and 2.

The numbers give the ranking. When two rules conflict, the rule with the lower number wins. The
rules are not weighed against each other case by case.

The rules come from discussion #477. They are worded more plainly here, and one point is
corrected: rule 3 there says it "should not violate rule 2 and 3", so it would limit itself.
It is read here as rules 1 and 2.

### 2. What each rule means on a screen

**Safe by default.** When the user opens a screen, every value on it is one the rules allow: a dose
the constraint solver calculated, a route the dose rule covers, a patient value read from the
platform. The user never has to correct a value to make it safe. Changing a value away from the
default is always a visible, deliberate act, such as editing a field or answering a confirmation.
It never happens as a side effect of opening a page or moving between fields. A value the rules do
not allow is marked with the reason, not only with a color.

**Efficient.** The user reaches a goal with as few actions as possible, without losing the
explicit steps that safety needs. A choice with only one possible value is made for the user. A
value the server can calculate is calculated, not typed. The cursor is on the field the user needs
next. Work already done is not lost when the user changes page, picks again or reloads.

**The UX follows the user.** The user decides in which order to work towards a goal. The interface
does not move the user to another page or take a page away. Where clinicians in different settings
work differently, for example in which field they fill in first, each site can configure this; it
is not fixed in code.

### 3. When two rules conflict

The ranking decides, and the design states what the losing rule gives up. Three conflicts come up
often:

- **Safety over efficiency.** A step is kept, even though it costs the user an extra click,
  because leaving it out would let an unsafe value through without notice. A change away from the
  default stays a deliberate act, even when the system can guess what the user wants.
- **Safety over control.** The user cannot take a path that would end in an order nobody can
  check. Instead, the page the user is on explains what is missing and who can supply it.
- **Efficiency over control.** When letting the user choose a path would mean redoing work that is
  already done, the interface takes the shorter path and the user stays where they are. The
  interface makes this choice for the user once and visibly. Where sites differ, the choice is
  configuration, not something the client decides.

The losing rule still counts for what it can. A refusal explains why (control). A step kept for
safety is a single action, not a form (efficiency). A choice made for the user can be changed per
site (control).

### 4. Decisions taken under the rules — amended 2026-09-26

The first version of this ADR listed four decisions taken under the rules: the button convention,
the reason shown in place when no dose can be shown, the dose dialog's field list as
configuration, and the two patient modes. This section is removed. An ADR states the rules. A
decision taken under them belongs to its issue and to the plan that builds it, where it can change
without changing the rules. The four decisions are recorded in
[#404](https://github.com/informedica/GenPRES/issues/404) and
[#394](https://github.com/informedica/GenPRES/issues/394),
[#977](https://github.com/informedica/GenPRES/issues/977),
[#978](https://github.com/informedica/GenPRES/issues/978) and
[#976](https://github.com/informedica/GenPRES/issues/976), and in
[the grouping index](../implementation-plans/ux-issue-grouping.md).

### 5. Design principles under the rules — amended 2026-12-02

**Status of this section**: Accepted (2026-12-02).

These principles apply the three rules to situations that come up on almost every screen. Each
principle names the rule it serves. They do not change the ranking. When a principle and a rule
disagree, the rule wins. When two principles disagree, the one that serves the lower-numbered rule
wins. A design that cannot follow a principle says so and states what is given up, in the same way
as section 3 asks for the rules.

The principles are not tied to one screen or one issue. They apply to every screen, now and in the
future, and change only when a rule changes or the project decides to work differently.

**5.1 Only safe options are offered** (rules 1, 2). A choice lists only the values the rules allow
for this patient and this order. A choice with only one possible value is made for the user. The
user never has to correct what the screen proposes to make it safe.

**5.2 Deviation is explicit, marked and justified** (rule 1). The user may change a value to one
the rules do not allow, but only on purpose. The screen then shows how serious the deviation is and
why: which limit was crossed and by how much, in words as well as in color. For a deviation that
matters clinically, the user must give a reason before the order can be completed.

**5.3 A notification offers the action that solves it** (rules 2, 1). When the user can solve the
cause of a notification from the current page, the notification offers that action, such as retry,
open the newer version, or go to the missing value. When no such action exists, the notification
says what is wrong and who can solve it. A notification never solves the problem on the user's
behalf without asking.

**5.4 Typing is the exception** (rules 1, 2). The user chooses values or steps through them instead
of typing them. Free text is used only where the content cannot be offered as a choice, such as a
reason for a deviation, a password or a search term. A typed value is checked against the rules in
the same way as a chosen one.

**5.5 Navigation follows the workflow** (rules 2, 3). The menu shows the steps of the work in the
order they are usually done, and keeps reference pages separate from the workflow steps. Finishing
a step may take the user to the next step, but never past a step that still has to be done. The
user can still open any page at any time.

**5.6 Show information only when it is needed** (rule 2). A field, filter, section or notice
appears only when it applies to the current patient and order. A screen does not show empty fields
or choices that cannot be made. Detail that is needed only sometimes is hidden, but can be opened
with one action. A menu item shows that its page needs attention only when it does.

**5.7 Work is never lost** (rules 2, 3). Changing page, picking again or reloading keeps what the
user has done. Before an action discards unfinished or unsigned work, the user is asked, and told
what will be lost. While the system processes a change, the user cannot start an action that
conflicts with it.

**5.8 A refusal says why and who can help** (rules 1, 3). When the system cannot do what the user
asked, it says so on the current page, names what is missing, and names who can supply it. It does
not show an empty screen or a general error.

**5.9 The same choices give the same result** (rules 1, 3). The resulting order depends on the
values chosen, not on the order in which they were chosen. The user can take any path, because
every path with the same choices ends in the same order.

**5.10 The screen is stable and predictable** (rules 2, 3). Controls stay in the same place when
their state changes, so the user does not have to look for them again. When the screen shows an
expected value while the system calculates the actual value, it marks the value as expected until
the calculation confirms it.

**5.11 The client does not decide clinical content** (rule 1). Values, limits, the order of fields
and the field the user should look at first come from the server, which holds the rules. The
client shows what it receives and adds no clinical advice of its own, in line with
[ADR-0001](0001-system-architecture.md).

**5.12 Differences between sites are configuration** (rule 3). When a habit or requirement differs
between hospitals or departments, such as which field comes first or which defaults apply, each
site sets it in configuration. It is not built into the interface for everyone.

**5.13 Actions look the same and sit in the same place everywhere** (rule 2). The action that
completes a task, the other actions, and the actions that remove something each have one style and
one place on every screen. An action that removes something is never placed where the user expects
the completing action.

## Consequences

- An implementation plan for UI or UX work starts by citing this ADR and names the rule that each
  design choice serves. A design choice that serves no rule can be rejected.
- A reviewer can reject a design by pointing at a rule here instead of arguing from taste, and an
  author can defend a design in the same way.
- A design that has to break a rule says so, names the rule and states what is given up, so that
  the screen is not quietly different from the others.
- Decisions taken under the rules are not recorded here. They are recorded in their issue and in
  the plan that builds them, which cites the rule by number. This ADR changes only when a rule
  or a principle changes; a decision taken under them never changes it.
- Discussion [#477](https://github.com/informedica/GenPRES/discussions/477) is closed with a link
  to this ADR. The wider UI and UX discussion
  ([#406](https://github.com/informedica/GenPRES/discussions/406)) stays open.
- *Amended 2026-12-02*: a plan or review may cite a principle from section 5 by its number, for
  example "5.3", instead of repeating it. A plan that cites a principle also cites the rule the
  principle serves.
- *Amended 2026-12-02*: when the current interface does not follow a principle yet, the gap is
  recorded as an issue against that principle. The principle is not weakened to match the
  interface.
- Changing a rule means rebuilding parts of the interface. That is why the rules are an ADR and not
  a page, and why a change to the ranking should be expected to cost as much as building it did.

## Alternatives considered

- **Leave the rules in discussion #477.** Rejected: a discussion does not record a decision, and a
  pull request cannot cite it as a rule in force.
- **A page under `docs/user-guide/` or `docs/roadmap/`.** Rejected: the user guide explains the
  interface to its users, and the roadmap holds what has not been decided yet. Neither records a
  decision, and the folder table in [ADR-0000](0000-documentation-rules.md) has no row that fits.
- **A design-system document.** Rejected for now. A design system describes components, spacing
  and color, and would be the right place for the shared components that are built. It is not the
  place for the ranking those components follow. If a design system is written later, it cites
  this ADR instead of replacing it.
- **Write the rules into `CONTRIBUTING.md`.** Rejected for the same reason
  [ADR-0000](0000-documentation-rules.md) gives for its own rules: how the project makes decisions
  is itself a decision, and belongs with the decisions.
- **Record the decisions taken under the rules here.** The first version did this in section 4, to
  show how the rules apply. Reversed on 2026-09-26: such a decision is a domain decision. Keeping it
  here meant changing the ADR whenever the decision changed, which is the job of the issue and the
  plan.
- **Keep the principles of section 5 in the plans only** (2026-12-02). Rejected: each plan repeated
  the same principles in slightly different words, and a reviewer could not point at one version.
  The principles are general and outlive any single plan.
- **Rank the principles as rules 4 to 16** (2026-12-02). Rejected: nobody would apply a ranking of
  thirteen items in practice. Each principle takes the rank of the rule it serves instead.
- **Describe the principles through the current screens** (2026-12-02). Rejected: a principle
  written in terms of the current screens has to change whenever the screens change, and it hides
  the places where the interface does not meet it yet.

## References

- [ADR-0000: Documentation Rules](0000-documentation-rules.md): why this is an ADR and not a page,
  and the form it takes.
- [ADR-0001: System Architecture](0001-system-architecture.md): the client runs outside the DMZ and
  calculates no clinical advice of its own, so the server sends design choices such as the dose
  dialog's field list.
- Discussion [#477 — UX design: 3 basic rules](https://github.com/informedica/GenPRES/discussions/477):
  the source of the three rules.
- Discussion [#406 — UI and UX design](https://github.com/informedica/GenPRES/discussions/406):
  the wider design discussion.
