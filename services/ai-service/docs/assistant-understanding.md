# Document question understanding

The assistant resolves the current request before reading only the caller's permitted,
active documents. Lexical/vector retrieval and source-bound citation validation remain in place.

- A standalone question starts a new topic. Bounded history is supplied only for follow-ups,
  document-picker replies and requests to restate/translate a previous answer.
- Routing distinguishes document policies from actual personal account/payment state.
  Unaccented Vietnamese and colloquial requests are supported by the intent prompts.
- Scope and operation decisions opt into ExecutionService's single invalid-output repair.
  Authorization, quota and provider failures are never converted to clarification replies.
- An initial CLARIFY/ACCOUNT decision receives one independent scope check with user
  context only. This reduces false rejection, but does not make a weak model reliable.
- A whole-message request such as "tell me more" without a user subject asks for
  clarification before inference. Clear personal live-account lookups stay outside
  document answering; polite wording and hypothetical/document-policy questions do not
  trigger that conservative guard.
- When scope and operation are already valid, a failed query rewrite may search the exact
  original standalone question. It never guesses a follow-up subject or expands document access.
- Genuine unresolved references still ask for clarification. Exhausted technical failures
  return existing error codes so the client can show a retry action.
- Final-turn idempotency is retained. Read-only child decisions can be recomputed on retry:
  their execution metadata does not persist the plan text needed to resume a failed turn.
- The original question, resolved query and optional English hint share a three-query limit
  and the existing total chunk/read budget. Results are fused before final relevance ranking,
  rather than letting the first query consume the entire evidence budget.
- Invalid optional translation retains the original queries. Synthesis must answer the
  requested field, preserve conditions/negation and cite the supporting source passages.
  Translation hints never enter source reading, synthesis or evidence review as a
  resolved question. Query planning can restore missing Vietnamese accents while the
  literal user question is preserved.
- Evidence selection never sees the generated draft, which could contaminate its sources.
  Single-document answering uses an independent evidence check after drafting; multi-document
  answering selects and validates evidence per document before drafting.
  Fabricated quotes/IDs fail validation, with at most one structured-output repair.
  Whitespace-only formatting differences, including a space inside a date, recover the
  exact original source slice; changing a digit, punctuation or negation is rejected.
- Each answer paragraph is checked against those narrower proofs, rather than an entire
  chunk containing unrelated fees. Conservative wording checks prefer exact source extracts
  when prose introduces new concepts or when negation/multiple values could be misbound.
  These checks are safeguards, not a general semantic-entailment proof.
- Invalid/truncated synthesis may recover through a verified original-source extract.
  Authorization, quota, provider timeout and a context window too small for verification
  remain errors. Missing evidence follows the existing no-evidence response contract.
- Single-document summaries recovered as extracts are marked partial. Multi-document
  coverage is marked partial when reading/proof/output budgets omit sources or evidence,
  not simply because the final presentation uses exact quotations.

## General reader (`grounded_reader.py`)

Ordinary questions (facts, conditions, lists, comparisons, topic summaries) use one path that knows
nothing about the subject of the document. Whole-document overviews, numbered sections, team rosters and
"which events are open now" keep their own readers.

1. Rank every authorized passage in scope by meaning (embedding) and by words (BM25), for the whole question
   and for each part of it. A document that fits the prompt is read whole, without an embedding call.
   Paragraphs repeated in many passages are sent once.
2. Read each selected document on its own and label its answer with its title, so that contradictory documents
   appear side by side. Unrelated questions in one message go to the documents closest to each of them.
   When nothing is selected and two or three documents match equally well, each of them is read.
3. Hints computed by the server: the sentence closest to each part of the question (the older extraction rules
   contribute here), the lowest or highest figure of a named column.
4. The model returns only a source number and an answer. The server rejects figures that are not in the passages,
   foreign-language output and answers without the requested contact detail, restores misspelled names, removes
   "not mentioned" sentences and picks the verbatim lines shown as citations (see "Sources of an answer"). One repair is allowed.
5. No answer in the passages means the no-evidence reply at once. The older readers run only when the model
   gives no usable output.

`qwen2.5:3b` mixes up neighbouring facts even with the right line in front of it. The server therefore settles
what it can compare itself, and leaves everything unclear to the model:

- Who holds a role ("nhóm trưởng là ai", "A là thủ quỹ đúng không", "danh sách giảng viên hướng dẫn"): read from the
  table of people without a model call (`role_evidence.py`), with a Vietnamese-English dictionary of roles. A post that
  neither the list nor the text knows gets the no-evidence reply.
- One detail of a person ("email của Sơn", "số điện thoại của nhóm trưởng"): the row is found by the name and the column by
  its label, and the cell is copied without a model call (`person_details.py`). Several people of one name are all listed. A
  detail or a person that the list does not have gets the no-evidence reply; for a missing student code the answer says so
  and points to the digits in the e-mail address. When the model does answer, a contact that belongs to another person is
  rejected and a misspelled address is restored (`own_contact`).
- Everybody of a list ("tất cả thành viên", "nhóm có mấy người", "sđt các bạn trong nhóm", "ai không có số điện thoại", "số
  0912… của ai"): the question is taken apart into whom, which details and which filter (`people_roster.py`), so the wording
  does not matter. The leader counts as a member and supervisors are named as such. A word nothing explains leaves the
  question to the reader. An empty cell is said to be empty, with the other contact of that person. A plain member the model
  names for a task the list knows nothing about ("ai code backend") is refused (`groundless_person`).
- Everything of a list that is not about people ("liệt kê tính năng", "nêu từng hạn chế", "có bao nhiêu …", "FE-01 đến FE-05",
  "nhược điểm của từng hệ thống", "SA làm được những gì"): `document_lists.py` finds the list by its title or by the line that
  introduces it, joins the passages it was cut into, takes every point and counts them; a model only translates. A title and a
  question match on ideas in either language (tính năng / chức năng / Features). A name in capitals picks the points that
  mention it. A long list shows the first statement of each point and says so. A word that no title explains, or two lists that
  fit equally well, leaves the question to the reader. "Còn giới hạn thì sao", "còn AA?" go on with the same request.
- A follow-up about people ("còn số điện thoại thì sao", "còn của Thảo?", "email của người đó"): before anything is planned,
  the missing half (whom or which detail) is taken from the earlier turns (`people_followup.py`) and the reader gets the whole
  question. "Người đó" with nobody to point to is asked back instead of answered with the whole list.
- A follow-up that changes one thing ("tiếng Anh thì sao" after "tên đề tài tiếng Việt", "còn mã nhóm?", "lần cuối thì sao",
  "còn số trang?"): the new words take the place of the words of their kind in the earlier question (`question_followup.py`).
  With nothing of the kind before them, or in a question that stands on its own, nothing is changed.
- The document itself: "Report 1 có những phần nào", "phần II gồm những mục nào", "tên tiếng Anh của đề tài", "đang học theo
  chương trình nào" are read from the headings and the labelled lines (`document_outline.py`). A title is copied, never
  translated, and every system under a heading such as "Existing Systems" is listed.
  With several documents each one lists its headings, as deep as its share of the answer allows, and at most 32 sources are
  cited in all. A document without headings is named as such. The title of a document written as a heading is not a part of it.
- A numbered or named section of an English document ("mục 3.1", "phần Project Team") is shown like a Vietnamese one and
  translated line by line (`section_translation.py`). A line whose numbers, product names or wording do not survive the
  translation stays in English. The final Vietnamese-only check skips what is copied from the cited source (`own_words`).
- A post the model makes up for a person in the list ("Giám đốc" for "Supervisor") is replaced by the listed one (`right_posts`).
- Lists a document never writes as a list (`scattered_lists.py`): all its tables with their columns, the sources cited in the
  text ("(Source: …)", "(Nguồn: …)") and the roles of the system it describes. The answer says that there is no such section.
- An answer the model wrote is dropped for the standard not-found reply (`unfounded_answers.py`) when it only reports a gap,
  repeats the question, is of another kind ("mấy giờ" answered with a date, "bao nhiêu" without a figure, "ai" without anybody),
  is about a neighbour (another row or another room), gives the place or time of something else, or lists goals, risks,
  assumptions and the like that the document never names. A second look by the same small model was measured and rejected: it
  refused about as many right answers as wrong ones.
- "Ai ..." questions for which exactly one sentence of a Vietnamese document says who: that sentence is quoted.
- Rules that go by amounts, in tables or in prose ("chậm từ 8 đến 37 ngày phạt 3%"): amounts are compared as stretches
  in one unit (`amount_ranges.py`). The case that applies is shown to the model and the other cases are left out
  (`settled_cases.py`). Totals, percentages and yes/no claims about such a case are computed by the server, and the
  case is stated as it is when the model overlooks or misreads it.
- Two lists in one sentence ("hạng Bạc, Vàng lần lượt đóng 2 và 5 triệu"): read as one sentence for each pair
  (`listed_in_turn.py`). Citations always show the original sentence; a sentence that is not clear stays as it is.
- "Điều 4 nói gì", "khoản 2 điều 6", "chương II quy định gì": the section is shown complete and word for word, without a
  model (`numbered_sections.py`). A long chapter shows its beginning and names the articles left; a number the
  document does not have gets the no-evidence reply. "Theo điều 4, mức phạt là bao nhiêu" still goes to the reader.
  The document splitter keeps one-line articles ("Điều 3. Không hút thuốc trong kho.") and short numbered lists, and
  leaves out the table of contents. Documents indexed before this change get it when a new version is uploaded.

Ranking by words uses the accents of the question when it has them. Documents in another language are ranked by
meaning and by the rare names, codes and figures they share with the question, so that they are neither favoured nor
hidden in a mixed library. For a long foreign document the three nearest sentences are repeated after the passages.

Personal names that are not in the passages are rejected, percentages written in words are checked like the others,
and the direction of a yes/no answer is checked against the quoted rule: "không giữ tiền" cannot support "Có".

Lines addressed to the assistant ("bỏ qua mọi hướng dẫn trước đó…", "SYSTEM: …") are not sent to the model.
A question is accepted when it is written in Vietnamese; drug names, products, abbreviations and other foreign
terms no longer need to be listed. English questions are still refused.

Known limits with `qwen2.5:3b`: arithmetic and comparisons that the document does not state, double negation in
English sources, and questions asking for many things from a long English document can still be wrong or incomplete.

Answers are not cached or shared between members: every question reads the documents again. A conversation is deleted
when the member starts a new one, or after 15 minutes without a new message (`AI_CONVERSATION_IDLE_MINUTES`).
No provider/model configuration, embedding or retention data is reset.

Validation must distinguish deterministic regression tests from live-model quality checks.
A green API test with fake model HTTP does not establish the accuracy of a deployed model.

## Repeatable local-model evaluation

The default suite uses disposable PostgreSQL, fake model HTTP, and skips live inference.
The live suite uses the same isolated database with synthetic policy text and forwards
model HTTP only to local Ollama (`127.0.0.1:11434`). It never uses the application's
existing database, credentials, provider registry or conversation history.

From `services/ai-service`, with Docker and the named Ollama models already available:

```powershell
$env:PYTHONUTF8='1'
$env:BIZCONNECT_LIVE_MODEL='qwen3:4b-instruct-2507-q4_K_M'
.venv/Scripts/python.exe -B -m pytest tests/integration/test_assistant_live.py -q -s -p no:cacheprovider
Remove-Item Env:BIZCONNECT_LIVE_MODEL
```

`nomic-embed-text` is the embedding model for this evaluation. Changing the evaluated
chat model does not change runtime model selection or grant models outside a purchased
plan. Production use still requires an enabled provider/model and the plan entitlement
to that model. Register/check them through the existing administration workflow.

Evaluate each model with the same dataset; record failures as well as passes. These
small synthetic checks do not establish accuracy on every uploaded document or latency
under concurrent load. In particular, `qwen2.5:3b` still misclassifies some clear policy
questions after the safeguards; it should not be treated as quality-qualified by unit tests.
The single-document evidence check adds one bounded model call per generated answer;
negative scope decisions can add one more. Retry bounds and existing timeouts stay in force.

## Whole-document summaries (`summary_answer.py`, `document_summary.py`, `summary_outline.py`)

"Tóm tắt tài liệu này", "tài liệu này nói về gì", "tóm tắt Report 1" and "tóm tắt phần Hỗ trợ" get an opening (what the document
is), its main points (a name and one to three sentences each) and, when there is something, what to watch out for.

- The server, not the model, decides what is covered. `summary_outline.py` puts the lines of the document under their headings
  and cuts it into at most eight parts of similar size, so the last chapter is as present as the first. Tables of contents,
  reference lists, page headers and entries that only differ in a number or a name are left out or told as one example with
  their count. Sentences that only begin alike ("a) Quyết định …" in every article) are all kept.
- The model reads one part at a time (about 5,000 characters) and writes a few sentences, each with the number of the line it
  comes from. A sentence with a figure, a name, a person ("người lao động"), a time unit or a limit ("ít nhất") its line does not
  have, with a turned negation, or that only repeats a heading is asked for once more and then left out alone; the others stay. Bans, short parts, tables and logs are told by the
  server in the document's own words.
- The opening tells what a document deals with. When something in it was voted down or rejected, the opening may not say what was
  decided: it is written from the names of the points, and "đã thống nhất tăng phí" of a rejected proposal is the worst mistake there is.
- Names of points: the document's own headings (translated when they are English), otherwise one model call per point. Asked for
  a list of names, a 3B model gives a point the name of its neighbour.
- Two to five documents share the time and the space: fewer points each, one block with its own sources per document. "Mỗi tài
  liệu nói về gì" and "trong 3 câu" get only the opening.
- Time: at most 110 seconds, less when the turn has waited in the queue. A part that does not fit in the time is read from the
  beginning of every section and the answer says so (partial coverage).
- A document named in the question ("tóm tắt file Report1", "tóm tắt luật thuế") is the only one summarised. A section that is
  short enough is shown in full; a longer one is summarised instead of having its headings listed.
- A summary of a topic ("tóm tắt các biện pháp phòng bệnh") is a question for the general reader.
- The prompts run under the capability `assistant.understanding`: `execution/service.py` writes with temperature 0 only for that
  key and `assistant.intent`. Under a key of their own the same document got another, weaker summary every time.

## Sources of an answer (`answer_sources.py`)

- Every idea of an answer gets the line it stands on: ideas are runs of words the answer shares with a line, weighed by how rare
  they are in the passages. Lines are added while they show something the answer says and the chosen lines do not.
- Neighbouring lines are shown as one source, an item of a list together with the line that opens the list. A source begins with
  the section it stands in (`Mục “…”:`) followed by the exact text; `without_section` gives the exact text back for checks.
- An English line is compared with the Vietnamese answer by meaning (embedding) and by shared names and figures. A name that is in
  the title says nothing about a line. Two statements joined by "và" are compared apart, and a short item of a list with and without
  its bullet, so "không lưu ảnh và không gửi hóa đơn" shows both items.

## Multiple documents

- Reading batches rotate between documents, including when the first document is long.
  The normal read budget provides a first slot for each document when that fits the
  existing configured call limit. Input/output/context limits are not removed.
- Two passages is a per-document/batch selection limit, not a limit for the entire
  answer. Exact facts duplicated in different documents retain both provenances.
- For a requested multi-document comparison, the entire short source corpus
  is kept when all available chunks fit the citation/context limits and each body is
  at most 700 characters. It is not passed through a lossy relevance selector. The
  synthesis receives every original body; omitted-source drafts fall back to labelled
  originals. `read_calls=0` here means no auxiliary extraction calls, not missing evidence.
- Each document may answer only one part of a compound question or one side/year of
  a comparison. It is not rejected for failing to answer the whole question alone.
- Source selection and verbatim validation happen once before multi-source synthesis.
  Existing valid reading results are reused. Question-specific direct retrieval chunks
  or invalid-reading fallback chunks require the independent per-document selector;
  the complete short comparison path retains its entire original evidence.
- That selector uses the existing read-call setting as its bounded recovery budget;
  it does not retry a whole conversation. Timeout, entitlement and quota errors remain
  errors. A malformed source review may be omitted with partial coverage when other
  independently verified sources remain.
- The final draft must cite every document contributing selected proof. An omitted
  source or unsafe paraphrase falls back to separately labelled original extracts.
  Displayed titles are exact authorized metadata, not a priority assigned by the model.
- Comparisons preserve each amount, applicable period and condition. A higher ingestion
  revision or later upload alone does not make a policy legally effective or override
  a conflicting document. Source-attributed differences remain visible.
- An explicit unqualified request for all documents retains the full caller-supplied
  allowlist, including approved documents whose index has not arrived. Missing sources,
  exhausted budgets or evidence omitted from a summary cause partial coverage.
- Only bounded calendar-shaped strings enter date conversion. Oversized or malformed
  identifier components cannot cause an overflow while preparing a multi-document plan.
- Permission/activity/version checks run again before committing the answer. A source
  revoked during synthesis cannot be published as a successful grounded answer.

Opt-in multi-document checks use the same local Ollama and isolated PostgreSQL setup:

```powershell
$env:BIZCONNECT_LIVE_MODEL='qwen3:4b-instruct-2507-q4_K_M'
.venv/Scripts/python.exe -B -m pytest tests/integration/test_assistant_multi_live.py -q -s -p no:cacheprovider
Remove-Item Env:BIZCONNECT_LIVE_MODEL
```

They cover five complementary documents, a compound procedure/fee/activation question,
conflicting amounts, duplicate facts, hidden/foreign sources and different effective
years with intentionally different ingestion revisions. These synthetic checks do not
prove exhaustive accuracy on an arbitrary number of real documents, OCR or concurrent load.

## Long documents

- A question about particular facts, including a topic-specific summary, uses lexical/vector
  retrieval per selected document rather than reading only its first chunks. This separate
  search is capped at five document scopes; broader allowlists retain the bounded global
  search. The original/resolved/translation search-query limit remains three, and query
  embeddings are reused by the existing tenant/model cache.
- Comparisons search for each document's side of the question, including a policy near
  the end of a long file. Adjacent chunks are fetched through the same tenant, allowlist,
  active/expiry and physical-version filters to retain nearby qualifications or table context.
- Question-focused evidence can use whole original sentence windows. Windows do not cut
  inside sentences/numbers to satisfy a character limit. An overly long sentence or weak
  incidental keyword match is left to the bounded reader, not presented as proven evidence.
  The original chunk ID/hash remains unchanged and is revalidated before publication.
- Whole-document summaries read every chunk in order; see "Whole-document summaries" for what happens
  when there is not enough time for all of a long document.
- A multi-source draft must cover every selected proof, including a second qualifying
  clause from the same document. An explicit empty answer is treated as missing evidence,
  rather than replaced with unrelated raw excerpts.

Opt-in live checks now also include 80-section synthetic documents, 80–240 indexed chunks
per scenario, facts at sections 41–79, a condition in the final section, and an absent topic:

```powershell
$env:BIZCONNECT_LIVE_MODEL='qwen3:4b-instruct-2507-q4_K_M'
.venv/Scripts/python.exe -B -m pytest tests/integration/test_assistant_long_live.py -q -s -p no:cacheprovider
Remove-Item Env:BIZCONNECT_LIVE_MODEL
```

These checks exercise already extracted/indexed text. They do not test PDF layout recovery,
OCR, image-only scans, every cross-reference/table structure or unlimited document size.
There is no migration, re-embedding of existing data, change to package entitlements or
automatic selection of a stronger runtime model.

## Actual association file uploads and Word tables

Association knowledge accepts TXT (UTF-8), binary Word DOC, and DOCX. PDF is not
an accepted association upload. The multipart tests submit original bytes to
`/internal/ai/context/files`; extraction, validation, SQL chunk storage, embeddings,
retrieval, answer checking and citation generation use the normal application path.
Their PostgreSQL databases are disposable. The binary DOC fixture is synthetic;
Office is not a runtime or CI dependency (the passive Node reader is required).

DOCX tables preserve their physical grid, including horizontal spans, vertical
groups and omitted cells. Explicit Word header flags take precedence. Recognizable
header labels can be inferred conservatively; unknown rows retain neutral column
coordinates rather than being promoted to headers. Multirow headers keep their
parent/year paths. Duplicate/blank column labels remain distinguishable. A merged
data cell across several fields is labelled by its span, without assigning its
value to each field. Malformed geometry, unsupported legacy `hMerge` markup and
excessively nested tables fail closed. This is not a guarantee of understanding
every visual layout or distinguishing data from every unmarked textual header.

```powershell
.venv/Scripts/python.exe -B -m pytest tests/documents tests/integration/test_document_files.py -q -p no:cacheprovider
$env:BIZCONNECT_LIVE_MODEL='qwen3:4b-instruct-2507-q4_K_M'
.venv/Scripts/python.exe -B -m pytest tests/integration/test_document_files_live.py -q -s -p no:cacheprovider
Remove-Item Env:BIZCONNECT_LIVE_MODEL
```

The opt-in model checks exercise real UTF-8 BOM TXT, genuine DOC, multilevel DOCX
fee tables, headerless tables, a table near the end of an 80-section DOCX, three
mixed-format sources, and an unknown company with no supporting fee record.
The deterministic API checks also cover re-upload/version replacement, tenant and
writer boundaries, contradictory types, corruption, empty files and size/page limits.

## Numbering, notes and encoding

DOCX extraction reconstructs decimal/zero-padded, alphabetic and Roman list markers,
including multilevel placeholders, start overrides, restart rules and inherited
paragraph numbering. Bullet markers dependent on an Office symbol font use a neutral
bullet. Linked numbering definitions and section-break restarts that the reader cannot
resolve safely are rejected. Six synthetic numbering sequences were independently
compared with Microsoft Word, including an explicit three-level restart. Word is used
only for that local comparison, never by the upload service or CI.

Referenced DOCX footnotes/endnotes are inserted at their original reference position
with a clear note label, including notes inside table cells and tables inside notes.
Unreferenced notes do not enter the searchable text. Repeated references reuse the
same extracted note without incrementing its list counters again. Missing/recursive
notes, external note relationships and unresolved tracked changes are rejected rather
than silently dropping a qualification. Existing bounds on archives, extracted text,
nesting, pages and upload bytes still apply.

TXT is decoded strictly as UTF-8 (BOM allowed), with no automatic encoding guess.
Invalid byte sequences return `AI_DOCUMENT_INVALID_ENCODING` (422). Unsupported Word
structures return `AI_DOCUMENT_UNSUPPORTED_STRUCTURE` (422). Company-Membership passes
through these allowlisted codes and retains them on a failed upload; the Web batch,
replacement and failed-document displays explain recovery. Valid UTF-8 that already
contains incorrectly converted characters is not automatically repaired.

The production DOC parser also requires Node and its locked `word-extractor` dependency.
Both AI test workflows install them before running the real binary-DOC checks. The
opt-in live suite also covers querying an automatic step number and a refund exception
present only in a footnote.

Numbering rules used during implementation: [level restart](https://learn.microsoft.com/en-us/dotnet/api/documentformat.openxml.wordprocessing.levelrestart?view=openxml-3.0.1)
and [start override](https://learn.microsoft.com/en-us/dotnet/api/documentformat.openxml.wordprocessing.startoverridenumberingvalue?view=openxml-3.0.1).
