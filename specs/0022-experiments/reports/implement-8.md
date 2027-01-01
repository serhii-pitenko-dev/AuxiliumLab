# 0022 implement-8: TD-1 to TD-3

Done: TD-1, TD-2, TD-3. Nothing is committed. No blockers. No test was changed.

Files, all in `src/AiSandBox.UI.Web/`: `wwwroot/css/app.css`, `Features/Training/Start/StartTrainingPage.razor`, `Features/Training/Start/VariantFields.razor`, `Features/Training/Experiments/ExperimentPage.razor`.

## Changes
| Finding | Change |
|---|---|
| TD-1 | `scroll-padding-inline-start: 17rem` on `.mud-table-container` of both tables: the largest width of the column (16rem) and room for the outline of the focus |
| TD-2 | With the switch on, the seed field and its text are in one `.row-group`. With it off, the field is rendered as before, without a group |
| TD-3, state | A period between the state and the time left: *Running, 2 of 10 ended. Time left for...* Without a time left the text is as before |
| TD-3, trace | `left: -1px` instead of `0` for the fixed column |
| TD-3, *Add setting* | New class `variant-add`: aligned to the top of the line, `margin-top: 0.1875rem`, so that its text is on the line of the number |

## Checks
Static pages with the markup of both pages as bUnit renders it (10 variants, 5 settings), the real `app.css` and the CSS of MudBlazor 9.17.0; headless Edge, Tab and Shift+Tab as real key events.

| Check | Before | After |
|---|---|---|
| Form, Shift+Tab through the table, 1280 / 600 px: fields under the column | 10 / 30 of 49 | 0 / 0 |
| Page of the experiment, the same at 600 px | 5 of 10, under the column or cut at the right edge | 0 |
| Shift+Tab from many scroll positions, 1000, 600 and 400 px, both tables: wholly / partly under the column | 62 / 155 of 520 | 0 / 0 |
| Trace, zoom 125, 150 and 175% | text of the cells is seen in the pixel left of the column | no text; only the lines between the rows go to the edge |
| Row of the seed with the switch off | | same markup except generated ids, same position |

- Chrome: only the pass through the tables was repeated, after the fix: nothing under the column.
- `full-tests.ps1 affected 64bb13b -Classes TrainingStorageTests`: exit code 0.
- Not checked in the running application: the Host on 5090 has the code of 51976ec. Test round 2 has to do it.

## Research
- Documented: `scroll-padding` is for regions covered by other content and applies to focus (CSS Scroll Snap 1, section 4.2, https://drafts.csswg.org/css-scroll-snap-1/; WCAG technique C43, https://www.w3.org/WAI/WCAG22/Techniques/css/C43).
- By experiment: for the trace, `box-shadow` and `border-collapse: separate` (used by MudBlazor for its fixed header) each left text visible; `left: -1px` did not. The cause is my reading, not documented: the browser rounds the edges of the column and the container differently when a pixel of the page is not a whole number of screen pixels.

## For the architect
- The seed field is a new component when the switch changes. The value stays, but a typed text that is no number should be lost then (from the code, not tried).
- Not changed, outside TD-1: with Tab forward at 600 px, a header of the experiment table that is partly cut at the right edge is not scrolled fully into view. In one pass 3 headers, before the change 2. They stay partly visible.
