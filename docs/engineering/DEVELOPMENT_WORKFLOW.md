# Development workflow

Define increment scope, non-goals, gates and dependencies; create an independent PR from current main. Owner policy changes require a dated ADR. No unrelated dependency upgrades or framework patches. The initial documentation commit directly to empty main is the explicitly requested bootstrap exception; subsequent increments use independent PRs.

## Plan, execute and review

Use the [laptop workflow](LAPTOP_WORKFLOW.md) to choose daily development, selected PR verification or extended qualification. One coordinator owns heavy work across all agents. Reuse useful build state and one publish per selected effective input set; resolve known edits before a formal run where practical. Track every participating output root and retire reproducible intermediates after preserving required proof.

Before expensive verification, write the concrete impact plan described in [Impact-based Incremental Requalification](INCREMENTAL_REQUALIFICATION.md). Map all applicable gates to candidate execution or justified inherited evidence. Include each reused receipt's original tested SHA, the full delta to the candidate, affected shared inputs, required historical builds and evidence locations. Do not interpret final-HEAD verification as an automatic full-suite rerun.

Review implementation, test scope and evidence independently. Fix findings and rerun checks affected by the fix on the final candidate. Recompute the delta and reuse decisions whenever HEAD or relevant inputs change. Verify executed checks against the actual candidate and artifact inventory; inherited evidence remains anchored to its original tested SHA. Record a composite acceptance receipt linking both to the final reviewed candidate, with explicit omissions and verification limits. Required PR CI must be checked at its actual SHA and remains independent of local evidence reuse.

If tests precede a documentation-only closeout commit, record both revisions, enumerate the complete intervening delta and justify why the tested application, harness and effective inputs remain applicable. If merge creates a different SHA, compare its tree and relevant inputs with the reviewed candidate. An identical tree establishes source equivalence, not a new execution. Any meaningful difference requires renewed impact analysis and affected checks. Never rewrite the tested SHA or imply that all evidence was executed on final HEAD.

## Acceptance and closeout

Merge only with authorization; no auto-merge without delegation. Verify main CI after merge and record its SHA and actual outcome separately. Update the roadmap, acceptance records and remaining gaps. Preserve failed attempts and missing evidence honestly. A previously accepted evidence item can support only its demonstrated scope and environment; it does not waive a new gate or a production requirement.

Status vocabulary: PLANNED, IN_PROGRESS, IMPLEMENTED_CANDIDATE, LOCAL_VERIFIED, CI_VERIFIED, BLOCKED, OWNER_ACCEPTED and CLOSED. Distinguish implementation, evidence and authorization; green CI is not full acceptance. A design or policy approval does not qualify its future implementation. DEV-02's [single-toolchain Owner decision](../decisions/DEV-02-SINGLE-TOOLCHAIN.md) is approved policy while its [implementation roadmap](../roadmap/WHMS-DEV-02-ROADMAP.md) tracks verified work and closeout per increment (DEV-02A CLOSED, DEV-02B CLOSED, DEV-02C CLOSED; G-DEV-EFFICIENCY PASS (LOCAL VERIFIED / OWNER ACCEPTED)).
