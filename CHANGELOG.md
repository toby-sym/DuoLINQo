# Changelog

## Unreleased

- Add LINQ/Hard snapshot variants for safe mutation in output-prediction and blank-completion styles.

- Add LINQ/Hard GroupBy variants for per-team point totals, with duplicate-team and empty-input references.

- Keep bank-growth checks on version format, topic/difficulty minimums, and exercise-style coverage.

- Add Methods/Hard second-distinct-maximum variants for demoting the former maximum and skipping duplicate maxima.

- Scope focused-retry history checks to variants in the current concept family.

- Keep focused retries on question variants the learner has not attempted before.

- Add a harder nullable fallback pair showing that a stored zero remains different from a missing value.

- Keep the dashboard hidden when account progress or a saved round cannot load, and offer a focused retry.

- Add hard interface comparer questions, including case-insensitive ordering and a custom descending comparison with edge-case references.

- Wrap long C# answer-choice tokens within phone-width cards.

- Preserve exercise-style and concept variety when recent-question filters leave only one fresh style.

- Add medium interface questions about `IDisposable`, scope cleanup, early returns, and exceptions.

- Add medium interface practice for writable `ICollection<T>` contracts and their `Add` and `Count` members.

- Add beginner safe integer parsing practice for valid, malformed, and out-of-range input.

- Extend beginner Distinct practice into medium DistinctBy questions that deduplicate records by a selected key.

- Revise a LINQ materialization hint so it teaches when to take a snapshot without naming the answer API.

- Darken the large heading accent and test its contrast against the app's pale theme surfaces.

- Add a LINQ/medium GroupBy pair that counts matching values within each group and distinguishes group counts from source counts.

- Add beginner LINQ Sum practice with negative values, empty-sequence behavior, and a Count-versus-total repair.

- Add a LINQ/easy Distinct pair that counts duplicate string values once, with empty, repeated, and case-sensitive reference checks.

- Add a Methods/easy `Stack<T>` pair that contrasts LIFO Pop/Peek behavior with FIFO queue operations.

- Add a Methods/medium pair for `List<T>.RemoveAll`, including duplicate-match and no-match references.

- Add a Methods/easy FIFO queue pair for Enqueue, Dequeue, Peek, and removal of the oldest item.

- Add a Foundations/hard pair for record value equality, object identity, and value-based HashSet membership.

- Add an Interfaces/hard pair for IEnumerable covariance and safe narrowing with OfType, verified across mixed and empty sequences.

- Add a Methods/hard pair for the second distinct maximum, with duplicate, negative, integer-boundary, and too-few-distinct-value references.

- Preserve concept and style variety after every question in a focused pool has been seen, while choosing older cards first among eligible options.

- Add a hard LINQ join pair for duplicate-key multiplication and counting unique matched IDs.

- Add paired LINQ practice for `All` on empty sequences and the non-empty guard needed by a stricter contract.

- Snapshot selected question and attempt content so in-flight rounds and review history survive retries and later bank edits.

- Add a Foundations/medium null-fallback card that distinguishes null from an empty string and avoids mutating the original value.

- Keep an advanced round moving if its separate progress refresh fails, so a retry cannot skip a question.

- Add a LINQ/medium SelectMany pair that practices filtering and flattening nested sequences, source order, and empty groups with C# reference checks.

- Preserve the medium dictionary lookup question ID for saved rounds and focus it on distinguishing a stored zero from a missing key.
- Normalize fill-in blank widths in duplicate-content checks and test the duplicate case in both validators.

- Reword the hard out-parameter hint around the meaning of an unsuccessful search.

- Cover keyboard-selected answer retention and focus when a learner requests a hint.

- Add a LINQ/medium method-writing variant that filters before taking the first two matches, with boundary, order, no-match, and empty-input references.

- Add a Foundations/medium method-writing retry for safe in-place list removal, with adjacent-match and empty-list references.

- Add a Methods/medium HashSet method variant with duplicate, empty-input, source-order, and non-mutation references.

- Add a Methods/medium maximum method variant with empty, single, all-negative, and tied-value references.

- Add a Foundations/easy average repair card that preserves fractions and avoids integer overflow, with C# reference checks.

- Add a LINQ/easy method-writing variant that filters original values before doubling them, with strict-boundary, ordering, empty, and non-mutation references.

- Initialize the active method draft before paint so fast typing cannot be overwritten by the first draft-state reset.

- Add a Foundations/easy interpolation repair card so learners practice activating value expressions, not only predicting their output.

- Add a LINQ/easy bug-fix variant for counting predicate matches, with strict-boundary and empty/no-match C# references.

- Add an Interfaces/medium method-writing variant for a fixed discount, with exact-zero and below-zero boundary references.

- Flush queued scratchpad drafts before recording an open-code response so a late autosave cannot target the next question.

- Add an easy Foundations method prompt for safe last-item access, covering empty, single-item, and multi-item lists.

- Add a Methods/easy bug-fix card for initializing loop counters to zero, with mixed, empty, and nonmatching reference cases.

- Add a Foundations/medium pair for case-insensitive string equality, with C# checks for case-only matches and exact whole-string boundaries.

- Refine the interface-dispatch hint so learners must read the contract to find the member name.

- Add paired LINQ/medium practice for deferred Where execution and materialized snapshots.

- Add a retryable Foundations warm-up pair for if/else branching and inclusive threshold checks.

- Prevent concurrent choice and code submissions from creating duplicate practice history for one card.

- Keep hint counts tied to pre-answer hints by rejecting hint requests after feedback is saved.

- Add medium-level exercises for dispatching and calling explicit interface implementations.

- Restate the selected multiple-choice answer in the focused feedback panel.

- Add beginner `IEnumerable<T>` practice that passes arrays and `List<T>` through the same method and checks empty inputs.

- Move focus into the custom session picker from every opener and return it to the opener when closed.

- Keep the phone code scratchpad at 16px so focusing it does not trigger mobile browser zoom.

- Let keyboard users leave the code scratchpad with Escape followed by Tab while keeping Tab indentation.

- Keep mobile sign-in fields at 16px and 44px tall to prevent focus zoom and make them easier to tap.

- Close the custom session picker with Escape and return focus to its opener.

- Added paired easy LINQ Any practice for empty-sequence behavior and replacing a sequence result with a boolean check.

- Register the draft-save visibility listener before paint so a fast tab switch cannot miss a pending save.

- Add four-space Tab indent and Shift+Tab dedent to the C# scratchpad, including selected lines.

- Pausing a round now waits for a pending method draft to save and keeps the editor open if saving fails.

- Added paired hard foundations practice that distinguishes widening from checked overflow detection, with maximum-value reference coverage.

- Added hard interface practice for inherited members, with reference coverage for reading and resetting a stored message.

- Added hard methods practice for preserving the first index of a tied maximum, with negative-score and empty-list references.

- Added hard LINQ ordering practice that distinguishes a secondary key from replacing the primary sort.

- Restore focus to the answer control after the learner reveals the final hint.

- Added paired easy foundations practice for integer remainders, including a negative odd-value check for parity.

- Added paired easy loop-counting practice with repeated-match, strict-boundary, negative-even, and empty-input references.

- Clarified negative input behavior in the hard capped-price exercise and added a regression check.

- Added paired medium HashSet practice for recognizing duplicates and keeping first-seen values.

- Linked practice prompts and C# snippets to answer controls and the scratchpad for screen readers.

- Randomized objective answer order per practice round while keeping it stable during a round.

- Added paired medium interface practice that compares indexed and count-only read-only collection contracts.

- Flush pending method drafts when the browser tab becomes hidden.

- Raised key phone topic, difficulty, and question-type labels to 12 px for easier scanning.

- Extended question-bank validation to catch symbolic answer tokens repeated in hints.

- Added a medium foundations family for null-conditional member access, with blank and output-prediction variants.

- Reworded the safe list-removal hint so it guides learners toward a predicate operation without naming the answer method.

- Added a paired hard foundations family that widens integer operands before addition, with positive, negative, and zero reference checks.

- Added a paired hard interfaces family for generic `IComparable<T>` constraints and comparisons, expanding the stretch pool beyond five fixed cards.

- Reworded three interface hints to guide learners without naming the answer property, access modifier, or contract.

- Reworded the hard LINQ snapshot hint so it teaches the separate-collection idea without naming the answer APIs.

- Added hard dictionary lookup practice for short-circuiting on missing keys and rejecting values below a threshold.

- Added two hard LINQ `GroupBy` blanks for counting records and summing grouped points, with repeated-key and empty-input reference coverage.

- Added two easy interface method-writing variants that read a property or call a method through the supplied interface contract.

- Added two medium LINQ method-writing variants that flatten nested sequences with SelectMany, including empty-group and order-preservation cases.

- Added two short dictionary `TryAdd` method variants with duplicate-key and zero-price reference cases.

- Added inclusive-boundary LINQ cards and two short filter methods so LINQ warm-ups can cover all four question styles.

- Return focus to the answer control after the learner reveals the final hint.

- Linked answer groups to their question title and prompt for screen readers.

- Extended question-bank validation to reject objective hints that repeat the correct answer.

- Reworded the LINQ predicate fill-in to keep the correct operator name out of its title, prompt, and hints.

- Added a paired medium dictionary concept for preserving existing entries with `TryAdd`, including existing and new key checks.

- Added paired beginner interface questions about declaring multiple contracts, with a compiled reference implementation and focused-round diversity coverage.

- Added an escaped-brace interpolation question with a reference behavior check.

- Added a third zero-based-index card that practices finding the final item with `Length - 1`.

- Fixed the session counter label for focused one-question retries.

- Added a focused one-question retry from recent practice history when an unseen variant is available.

- Added an account-scoped recent practice trail with expandable answers, explanations, hints, and references.

- Increased paused-round guidance to phone-readable type and added contrast checks for the resume card.

- Added a clear paused-round card so learners can resume the saved question without mistaking it for a new set.

- Clarified missed-answer feedback to reinforce that attempts count as practice.

- Count objective cards tried regardless of answer correctness so progress reflects practice rather than lucky guesses.

- Covered the open-code submit, compare, review, and progress path in the learner-flow tests.

- Labeled the error and retry toast dismiss controls for screen readers.

- Added an equal-to-minimum case to verify the strict threshold in the LINQ sum question.

- Grouped custom-picker topics for assistive technology and return keyboard focus to the opener when the picker closes.

- Exposed the custom session picker’s expanded state and named region to assistive technology.

- Aligned bank validators so open-code reference examples require useful case names, nonblank inputs and expected results, and unique names.

- Updated the interface fill-in hints so they guide attention to the contract without giving away the method name; bumped the question bank to 1.14.2.

- Wrapped long prompt and reference code on phone layouts so signatures stay visible.

- Enlarged the method scratchpad on desktop so code is easier to read and more lines fit while writing.

- Enlarged prompt and reference code on phone layouts from 11px to 12px.

- Require a visible code blank in fill-in-the-blank questions in both bank validators.

- Reworked the medium interface-dispatch card into a true fill-in-the-blank prompt and bumped the bank to 1.14.1.

- Added API regression coverage that anonymous clients cannot read progress or start a practice round.

- Added a regression check for accessible progress when a saved round resumes mid-session.

- Added an accessible round progress indicator that announces completion and the current question.
- Clarified the non-empty input assumption for a maximum-value question and bumped the bank to 1.14.0.

- Added the first C# practice loop with four topic areas, three challenge levels, hints, explanations, fresh retries, saved sessions, and account-scoped progress.
- Added a versioned question bank with offline templates and validation; open-code responses are self-reviewed and never executed.
- Added local Docker Compose development, root-built same-origin production Docker configuration, deployment guidance, and unit plus API flow coverage.
- Fixed the root Docker build context so it validates the same question bank used by the API before publishing the UI.
- Added roving focus and arrow, Home, and End keyboard navigation for answer choices.
- Disabled HTTP caching on API responses so account-specific practice data stays out of shared caches.
- Added an account-restoration screen that keeps saved progress hidden until the current session loads.
- Expanded question-bank duplicate detection to catch repeated prompts across topic labels.
- Saved open-code scratchpad drafts to the signed-in learner's in-flight round for reliable resuming.
- Added a live scratchpad save status so learners can see pending, saved, and failed drafts.
- Expanded the bank to version 1.1.0 with close code-practice variants for all six write-method concepts.
- Balanced Quick Play across question styles and topics when the authored pool allows it.
- Expanded the bank to version 1.2.0 with same-topic sibling variants for every concept and kept retries within the learner's chosen topic and concept.
- Extended question-bank validation to catch repeated code and answer content even when prompt wording changes.
- Fixed hint counts after each reveal and announced new hint text to assistive technologies.
- Replaced incomplete sign-in tab semantics with an accessible account-mode toggle group.
- Kept keyboard and screen-reader focus on the current question, answer feedback, and next step as a round changes.
- Refined duplicate choice checks to ignore formatting spaces while preserving meaningful spaces and case-sensitive C# outputs.
- Increased contrast for practice instructions, metadata, hints, feedback, and small-screen labels; added an automated WCAG AA color check.
- Increased phone text sizes across prompts, answer choices, hints, feedback, and the session picker; added a mobile typography check.
- Serialized scratchpad autosaves so rapid edits cannot finish out of order, and save the current draft before signing out.
- Expanded the offline LINQ question family with four reference-checked variants, giving LINQ warm-up a full five-card focused round.
- Added three foundational interface cards, bringing that topic's warm-up pool to a full five-card round with output prediction, filling, and bug fixing.
- Added two methods-and-collections warm-up cards, completing its five-card pool while retaining prediction, filling, bug fixing, and code-writing practice.
- Added a nonempty-average code prompt for Foundations warm-up; all four topic warm-up pools now support full five-question rounds.
- Added three medium interface questions across prediction, bug fixing, and code writing; Interfaces steady can now fill a full five-card round.
- Added two LINQ steady questions about Where, Take, and Select order; LINQ steady now has a full five-card pool with a fill-in retry variant.
- Added two Methods steady dictionary questions about stored zero values; Methods steady now has a full five-card pool and a fresh same-concept retry.
- Added a safe list-removal prediction variant; Foundations steady now has a full five-card pool while stretch rounds continue to disclose their shorter pools.
- Expanded each topic's stretch pool with a reference-checked fifth card; every topic and difficulty now supports a full round, and sparse-round API coverage uses a narrowed test bank.
- Added database-backed resume checks for revealed hints and incorrect-answer explanations, plus UI coverage that shows a restored hint.
- Added a production-image CI smoke check that migrates a clean Postgres database and verifies the health and same-origin UI routes.
- Added a learner-flow UI test for hint-first practice, explanatory miss feedback, fresh concept retries, and focus moving to the new question.
- Extended the production-image smoke check to resume a signed-in learner's hinted round after an app restart and confirm attempts stay private between accounts.
- Clarified custom session selection with a selectable Mixed level and guidance when no topics are selected.
- Enlarged core phone controls to a 44px minimum tap area and added checks for control height and close-button width.
- Added rendered practice coverage for arrow, Home, and End keyboard navigation in the answer radio group.
- Replaced the duplicate sparse-round toast with persistent, singular-aware pool-size guidance announced politely to screen readers.
- Added same-difficulty sibling variants for three focused retry gaps and strengthened both bank validators to enforce the guarantee.
- Avoided repeating a topic-and-concept family within a practice round when another family remains available in the selected pool.
- Stabilized keyboard-navigation coverage by waiting for the screen-change focus transition before sending option keys.
- Replaced biased Surprise Me topic shuffling with uniform sampling and added exhaustive pair-distribution coverage.
- Added a C# regression check that rejects cross-level-only retry siblings.
- Made in-flight session starts idempotent per account, including simultaneous requests.
- Verified that a completed round's five questions are avoided in the next Postgres-backed round.
- Covered the least-recently-seen fallback when an eligible pool has no fresh questions left.
- Confirmed session and hint-resume responses hide solutions until the learner submits an attempt.
- Verified a second answer on the same card is rejected and does not turn a miss into a solved question.
- Exercised Identity sign-out and password login while confirming the learner's in-flight round resumes.
- Bumped the bank to 1.13.0 and fixed the nonempty-average reference to convert values before summing; added an integer-overflow edge case.
