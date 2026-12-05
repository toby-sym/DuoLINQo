# Question bank

The API loads a static, versioned bank from `src/DuoLINQo.Api/QuestionBank/question-bank.v1.json`. Each card has a stable `id`, `topicId`, `difficulty`, `type`, `variantFamily`, and tags. The bank's `bankVersion` and `schemaVersion` let later batches evolve without making question generation part of normal play.

Bank version 1.14.32 contains 116 cards across LINQ, methods and collections, interfaces, and foundations. Foundations/easy now has four retryable concept families: string interpolation, zero-based indexing, integer remainders for arithmetic and parity, and preserving fractional averages. The hard capped-price prompt now states that negative prices and discounts are treated as zero. Every topic-and-difficulty pool has at least five cards for a full round. LINQ/easy has five retryable concept families: filtering and shaping with Where and Select, checking for a match with Any, counting matches with Count, inclusive threshold filtering, and writing short Where methods over numbers and strings. Methods/easy has four retryable concept families: finding the first match, checking collection membership, looking up dictionary values safely, and counting matching values with a loop. Methods/medium now has four retryable concept families: finding a maximum, looking up dictionary values, adding a value only when its key is new, and keeping unique values with `HashSet<T>.Add`. Methods/hard now includes a dictionary guard family that requires both a found key and a qualifying value, plus first-maximum-index practice for preserving the earliest tied winner and handling an empty list. LINQ/medium now includes a SelectMany family that teaches flattening nested sequences with two short method-writing variants. LINQ/hard now includes grouped Count and Sum cards with repeated-key and empty-input reference checks, plus paired secondary-ordering cards that preserve a primary key with ThenByDescending. Foundations/medium now covers four retryable families: safe list removal, safe averages, null-coalescing fallbacks, and null-conditional member access. Foundations/hard now includes a paired integer-widening family that prevents overflow by widening before addition, plus an explicit checked-arithmetic family for throwing when an int result is out of range. Each hard topic pool now has nine cards across four concept families and all four exercise styles. Interfaces/medium now includes a paired collection-contract family: `IReadOnlyList<T>` provides indexed reads and `Count`, while `IReadOnlyCollection<T>` exposes size and iteration. Interfaces/easy now has four retryable concept families: dispatch through an interface, matching an exact implementation signature, declaring multiple implemented interfaces, and writing methods that use interface members. The last family has property-reading and method-calling variants. Interfaces/hard now includes generic `IComparable<T>` constraints for ordering two items, plus inherited members from a derived interface contract, with the new pair expanding the stretch pool. All four card types appear, and every topic, concept family, and difficulty combination has an authored sibling variant for a focused retry. If a future filtered pool contains fewer than five cards, the API marks that round as sparse and uses the available cards; the integration suite exercises this with a narrowed test bank.

## Answer and feedback rules

`predict-output`, `fill-blank`, and `fix-bug` use named options and one `correctOptionId`. Every `fill-blank` code snippet uses a visible `___` marker at the gap. The API returns choices without the answer key, then records the selected option and returns the explanation after submission. The bank checkers reject missing blank markers, duplicate IDs, repeated prompts, duplicate code-and-answer content, duplicate choice wording, invalid answer keys, missing hints, hints that repeat the correct choice, short or blank reference-case details, duplicate case names, and missing topic/level coverage.

`write-method` has no correct choice and never receives an automatic pass/fail result. It provides an editor, ordered hints, review criteria, a reference approach, and representative and edge reference cases. Submitted code is stored with the account's attempt history but is not executed. Only marking the comparison as reviewed updates that separate progress counter.

## Offline templates and new batches

`client/authoring/question-templates.v1.json` is a versioned example of a parameterized family. Its materializer computes the trusted reference transformation for each parameter set, checks the supplied expected output and answer choice, and writes ordinary static questions into the bank. The LINQ filter-and-scale family includes negative values, strict-boundary ties, different multipliers, and single-result cases. It only runs when explicitly invoked; play reads the finished JSON and never calls an LLM.

Preview and then materialize a template batch from the repository root:

```sh
npm run materialize:templates --prefix client
npm run materialize:templates --prefix client -- --write
```

For an offline LLM-authored batch, ask for complete question objects or a new template batch in this schema, review the C# behavior and answer key, check the standard and edge examples, then run:

```sh
npm run validate:bank --prefix client
npm test --prefix client
dotnet test tests/DuoLINQo.Api.Tests.csproj
```

Shared `variantFamily` values let a learner retry a missed concept with an unseen card from the same topic and concept family. Fixed-level rounds keep retries at the current level; mixed rounds may use any level in that topic family. The validator requires a same-level sibling for each topic-and-concept family, and the API reports when a learner has used every eligible unseen family member rather than switching topics or concepts. During session planning, the API also avoids repeating a topic-and-concept family when another authored family is available. `tags` support future review or filtering. The API avoids the last 30 distinct questions when enough alternatives exist; when the pool is smaller, it uses older questions and reports the shorter set. Runtime question selection is deterministic in shape and randomized only among authored cards—there is no runtime LLM call or template expansion.
