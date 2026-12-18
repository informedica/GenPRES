# Implementation plan for issue #2547: render only the views a message changes

2026-12-18. Drafted for review. Function names are from `master` at `b4f69d08`. The code was prototyped first in the
worktree `GenPRES-2547-render-perf`, which is based on `a88075fe`; between the two commits the client project did not
change, and Client.Core changed only in comments. This implementation plan migrates that prototype.

## Problem description

Every Elmish message renders the whole React tree of the client, whatever part of the state it changed. One interaction
sends several messages, so a select on the Prescribe page renders 12,000 to 22,000 components and the prescribe button
blocks the page for more than half a second. The issue has the measurements and the causes.

## Requirements

Unknown.

## Approaches considered

To let a view skip a render:

1. A memo component that takes the values a view depends on and renders the view again only when one of them changed.
   Each AppEnv interface gets a member with the values its other members read, so a view lists the interfaces it
   reads.
2. A React context per concern, read with a selector, so a view renders when its selected part changes.
3. Several Elmish programs, one per concern, so a message renders only the views of its program.

For the controls of the shell while a request is under way:

1. Every control is disabled, as today, so every control renders when a request starts and when it ends.
2. One inert layer over the title bar, the side menu and the patient panel.

For the selection in a data grid:

1. The grid keeps the controlled selection model.
2. The grid keeps the selection itself and reports it.

## Chosen approach

The decisions are the user's, from the prototype, all on 2026-12-18:

- **Approach 1, the memo component**, with a member `Deps` on the AppEnv interfaces.
- **One inert layer** over the shell while any request is under way. Controls no longer turn grey during a request.
- **The data grid keeps the controlled selection model.**
- **The workbench totals get an interface of their own**, so the Prescribe page does not render when the totals arrive.
- **A page memo depends on the busy value of its own page only**, not on the busy values of every page.
- **The search of a list waits 200 ms after the last key** before it filters the rows.

Three findings from the prototype, which need no decision but shape the steps:

- **A memoized view must list everything its handlers use.** The side menu kept an old dispatch and stopped working
  when its memo did not list the dispatch. A command of an AppEnv interface therefore only dispatches, or reads the
  latest state through a reference, never the state of the render that made it.
- **The first visit to the Order Plan was slow because of CSS, not because of React.** Of the 670 ms of the prescribe
  click, 438 ms went to emotion inserting the style block of a data grid again for the table with growing rows. Styling
  the growing rows from the container gives every grid the same class.
- **The page switch can paint before the new page renders.** With a deferred page, the click paints first and React
  builds the new page in a transition. The shell shows the last committed page element until then, so the old page
  neither renders again nor shows the state the message left it in.

## Confidence

Medium. The render counts and the interaction times below are measured on the prototype, and every step was checked
in the app. The risk is a view that misses a dependency and shows an old value or sends from an old state; such a bug
shows only when the missed value changes. Each step therefore lists the values a memo depends on, and the review checks
them against the view.

Measured with a React commit hook and Chrome with the CPU slowed 4 times, patient ICK 12 years 34 kg:

| Step | Renders, base | Renders, prototype | INP base (ms) | INP prototype (ms) |
| --- | --- | --- | --- | --- |
| Menu Voorschrijven | 4,650 | 1,509 | 120 | 88 |
| Noodlijst search, 10 keys (INP of the slowest key) | 17,430 | 3,032 | 88 | 48 |
| Select medication | 12,161 | 1,581 | 176 | 104 |
| Select route | 12,249 | 999 | 136 | 56 |
| Select indication | 22,004 | 4,164 | 152 | 72 |
| Prescribe, to the Order Plan | not counted | not counted | 592 | 64 to 96 |
| Order Plan dialog, frequency step | 11,521 | 7,165 | 120 | 112 |

The renders before the prescribe row are from a development build, the INP from production builds. The prescribe INP of
the prototype is from an unminified production build after steps 4 and 7; the INP of the other steps is from the
prototype before those steps.

## Open points for the user

1. **The list of every page.** `GenPres.fs` has one; step 3 needs one in `App.fs` for the busy values of every page.
   Options: a second list in `App.fs`, as in the prototype, or one list `Page.all` in Client.Core, written and tested in
   a script first, which `GenPres.fs` and `App.fs` both use.
2. **Interfaces that no memo reads.** The decision was a `Deps` member on every AppEnv interface. No memo of this plan
   reads `IStartup`, `IFormulary`, `IParenteralia`, `IInteractions`, `IResources`, `ILogAnalyzer`, `IEmergencyList` or
   `IContinuousList`. Options: add their `Deps` in step 5 (about 70 lines more), or add a `Deps` when a memo first reads
   the interface.
3. **Names for the components.** The issue asks for a name per component instead of 37 named `View`. The prototype does
   not do this. Options: a last step in this plan, or an issue of its own.

## Steps

Each step is one pull request, and a step starts after the pull request of the step before it is merged. The line counts
are the added and changed lines of shipped code under `src/`, estimated from the prototype without its diagnostics.
The code is ported by hand, edit by edit. All the code is in `src/Informedica.GenPRES.Client`, which is Fable code that
cannot run in FSI and has no test project; Client.Core does not change, unless open point 1 chooses `Page.all`. Every
step runs `dotnet run servertests` in full, and is checked in the app with a production build, by the render counts of
a React commit hook and the INP of real clicks, with the steps of the table above. The numbers in the steps are those
the prototype measured; the prototype built the parts in another order, so the counts after a step can differ.

| Step | Content | Lines |
| --- | --- | --- |
| 1 | The side menu program starts only for a new language | 15 |
| 2 | The memo component and the memoized shell | 170 |
| 3 | One inert layer over the shell while a request runs | 60 |
| 4 | The data grid gets equal props | 135 |
| 5 | The Prescribe page, the Order Plan page and the totals bar in a memo | 120 |
| 6 | The order dialog starts again only for another order | 45 |
| 7 | The page switch in a transition, and a memo per menu item | 60 |

Steps 1 and 6 do not depend on the memo component and can move in the order.

### Step 1: the side menu program starts only for a new language

About 15 lines.

- `Pages/GenPres.fs`: the local `useElmish` takes the deps `[ lang; terms ]`. Today it also takes the page and the order
  context, so every page switch and every order context change starts the program again: the side menu renders twice
  and a menu the user closed opens again.
- `init` no longer takes the page and selects no item. `SideMenuClick` only changes the page. The view selects the item
  of the page it shows, so a page change that does not come from the menu, such as the help button, selects its item as
  well.
- Check in the app: a closed side menu stays closed through a medication select; the selected item follows every menu
  click and the help button.

### Step 2: the memo component and the memoized shell

About 170 lines.

- `Components/Memo.fs`, new, in the project file before the components:
  - `Memo.View deps render` renders the element of `render` again only when one of `deps` changed. `deps` is a
    list of arrays: the `Deps` of every interface the subtree reads, and an array of the other values its props and
    handlers use.
  - The comparison is structural for arrays, plain objects and F# values, and by reference for functions and React
    elements. Fable's own equality walks into the fibers of a React element.
  - The diagnostic of the prototype, which records the changed dependencies in `window.__memoDiffs`, is not migrated.
- `AppEnv.fs`: `ILocalization`, `ISettings`, `ISession`, `IPatient`, `IAuthentication` and `IBusy` get
  `[<Mangle>]` from `Fable.Core` and a member `Deps: obj[]`, with the values the other members read. Mangle gives each `Deps`
  a name of its own, because one object implements all the interfaces. A change of the attribute needs a full Fable
  compile; the watch compiles only the changed files.
- The `Deps` of `IBusy` are the requests in progress, which `Any`, `Page` and `BusyLayer` all read. The patient panel
  and the title bar therefore also render when a request starts or ends; step 3 replaces these `Deps`.
- `App.fs`:
  - `Projection` fills each `Deps` from the same `Client` accessors its members call.
  - `Projection` takes a function that returns the latest state, from a reference the view sets on every render.
    Every command that reads the state reads it through this function: `ISession.Close`, and the row choice and the
    prescribe of the emergency list and the continuous medication list.
  - The `Global.Context` value and the counting value are memoized on the values they hold.
- `Pages/GenPres.fs`: the patient panel, the title bar and the side menu are each in a `Memo.View`:
  - patient panel: `IPatient`, `ILocalization`, `ISettings`, `ISession` and `IBusy`;
  - title bar: `ISession`, `ILocalization`, `IAuthentication`, `IBusy`, the title, the hospitals and the local
    dispatch;
  - side menu: the open state, the mobile flag, the menu items and the local dispatch.
- Check in the app: a menu click no longer renders the patient panel (today three times, 1,770 renders); the title bar
  and the side menu render once on a page switch; login, logout, the language and hospital menus, closing the session
  and every patient field work.

### Step 3: one inert layer over the shell while a request runs

About 60 lines.

- `AppEnv.fs`: `IBusy` keeps `Any`; `Page` and `BusyLayer` move to a new interface `IPageBusy`, with its own `Deps`.
  With one interface, the busy state of any page changed the dependencies of every view that reads `Any`.
- `App.fs`: the `Deps` of `IPageBusy` are the values of `Page` and `BusyLayer` for every page, not the requests, so
  they change only when a page is disabled or enabled. This needs the list of every page, see open point 1.
- `Pages/GenPres.fs`:
  - The boxes around the title bar, the side menu and the patient panel get `inert` while `IBusy.Any`. The side menu
    sits in a box with `display: contents`, so the layout does not change.
  - The menu items no longer take `IBusy.Any` as their disabled flag; only the Settings item stays disabled, without a
    login. Otherwise every menu item renders when a request starts and when it ends.
  - The drawer of the side menu on a phone is a portal outside the layer, so its click checks the busy state through a
    reference.
  - The disabled overlay of the page reads `Page` and `BusyLayer` from `IPageBusy`.
  - The memo dependencies of the patient panel and the title bar no longer hold `IBusy`.
- `Components/TitleBar.fs` and `Views/Patient.fs`: the `disabled` flags for busy are removed.
- `Views/Prescribe.fs`, `Views/Nutrition.fs` and `Views/OrderPlan.fs` read the busy value of their page from
  `IPageBusy`.
- Visible change: the controls of the shell no longer turn grey during a request; they take no click, key or focus. A
  select list or menu that is already open when a request starts stays usable, because MUI puts it in a portal.
- Check in the app: a select on the Prescribe page renders the shell no longer (select medication 8,169 to 6,993 renders
  in the prototype); during a request, the title bar, the side menu and the patient panel take no click and no key;
  after the request they work again; on a phone the drawer takes no click during a request.

### Step 4: the data grid gets equal props

About 135 lines.

- `Components/Memo.fs`: `useStable` returns the value of the previous render when the new value is equal by structure,
  so its reference stays the same. `useStableFn` returns one function for the life of the component that calls the
  latest function. They come with this step, the first that calls them.
- `Components/ResponsiveTable.fs`. The DataGrid puts every prop into its root context, so one new prop renders every
  cell. The grid gets the same values while nothing changed:
  - the rows, the selected ids, the columns and the sx through `Memo.useStable` and `React.useMemo`;
  - `onColumnWidthChange`, `onRowClick` and the selection change through `Memo.useStableFn`; today
    `onColumnWidthChange` is new on every render and renders every cell on every key of the search;
  - `isRowSelectable` and `getRowClassName` memoized on the rows that cannot be checked and the marked row;
  - the initial state and the slot props made once.
- The search: the field shows the typed text at once, and the rows are filtered once no key came for 200 ms.
- The growing rows are styled from the container box, with selectors that name the grid root, so that they outrank the
  cell padding of the striped style. Every grid then has the same sx, and emotion inserts the style block of the grid
  root, about 150 rules, once instead of once more for the Order Plan table.
- `Views/EmergencyList.fs`: the two cell renderers move to module level, so the columns stay equal.
- Check in the app: 10 keys in the Noodlijst search 11,245 to 3,032 renders; typed "ad" shows 12 rows once the typing
  stops, and clearing shows all 14; checking a row, the column widths, the density menu, print and the row click work.
  On the Order Plan, the rows keep their height in each density: standard 52 px, compact 36 px, comfortable 67 px.

### Step 5: the Prescribe page, the Order Plan page and the totals bar in a memo

About 120 lines.

- `AppEnv.fs`: `IOrderContext`, `IOrderPlan`, `INutrition` and `ISigning` get `Deps`; `ISigning` gets Mangle as
  well. The totals move from `IOrderContext` to a new interface `IWorkbenchTotals`, so the Prescribe page does not
  render when the totals arrive.
- `App.fs`: the `Deps` of these interfaces, and `IWorkbenchTotals`.
- `Pages/GenPres.fs`:
  - The Prescribe page in a `Memo.View` with `IOrderContext`, `IOrderPlan`, `IPatient`, `ILocalization` and the busy
    value of the Prescribe page.
  - The Order Plan page in a `Memo.View` with `IOrderPlan`, `ISession`, `ISigning`, `ILocalization`, `IBusy` (one button
    waits for any request), `IPatient` (the patient notice) and the busy value of the Order Plan page.
  - The content of the totals bar in a `Memo.View` with the page, the language, `ILocalization`, and per page the
    interfaces its totals read: Prescribe `IWorkbenchTotals`; Nutrition `INutrition` and `IOrderPlan`; Order Plan
    `IOrderPlan`. The totals bar reads `IWorkbenchTotals`.
- The commands of these pages and of the dialogs on them only dispatch. The review checks this for each command they
  call.
- Check in the app: select medication 3,800 to 1,581 renders, route 3,242 to 999, indication 11,337 to 4,164; the totals
  bar shows the totals on Voeding, Order Plan and Prescribe and the new volume after an indication; prescribing adds the
  row; on the Order Plan the dialog, the steps, check and uncheck, delete, sign and the newer plan bar work.

### Step 6: the order dialog starts again only for another order

About 45 lines.

- `Views/Order.fs`:
  - The local `useElmish` takes the id of the order shown as its dependency, not the order context. Today the program
    starts again for every answer, which costs a commit of about 600 renders, twice per change in the dialog.
  - The update of the program calls the update of the latest render through a reference, so a pick or a step is sent
    from the order and the context the dialog shows now.
  - The component and the item shown are derived during the render from the state, through `init` with the state as
    the kept tab, so `DialogTabPolicy.tab` still chooses another component when the one of the state is gone.
  - The field that is changing is cleared during the render that sees a new settled or refused context, not in an
    effect after the commit.
- Check in the app: open Bewerken 4,357 to 3,752 renders, a pick 5,146 to 3,178. Paracetamol tablet: pick 500 mg, the
  frequency and amount steps, Reset and Ok. Morfine continuous with NaCl 0.9%: switching the component, a pick that
  keeps the component selected after the answer, and a dosering pick from the recalculation list. A component that
  disappears after an answer was not found in the demo data; the reviewer may know such an order.

### Step 7: the page switch in a transition, and a memo per menu item

About 60 lines.

- `Pages/GenPres.fs`:
  - The shell reads the page through `useDeferredValue` from React, imported directly because Feliz has no binding.
    The deferred value is the index of the page in the list of pages: a union case can be a new object on every
    render, and the deferred value compares by reference.
  - While the deferred page differs from the page, the shell shows the page element of the last commit, which a layout
    effect stores. In the prototype the element was first stored during the render; a transition render that React
    started again then set it, and the Order Plan table showed under the title Voorschrijven.
- `Components/SelectableList.fs`: each item is a `Memo.View` on its icon, text, selection, color and disabled state. The
  click goes through `Memo.useStableFn`, so the item does not depend on the callback.
- Check in the app: the prescribe click 144 to 64-96 ms INP; the Order Plan appears with its title, selected menu item
  and table in one commit, and the Prescribe page stays as it was until then; every menu page switches with the right
  title, selected item and content; the side menu renders 57 components on a page switch instead of 221.
