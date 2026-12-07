# WHMS-00C merge verification and main CI follow-up

## Merge provenance

Owner explicitly authorized merge and closeout of [PR #3](https://github.com/chung6a8m/MyWHMS/pull/3) at reviewed HEAD `7b72b1b74058bed6c1ba38693e12d64f7715c7cb`. The PR was made ready and merged with an expected-head lock on 2026-12-07. Merge commit: [e1cff3527896942b06347a5fb3f6cfd848c056c6](https://github.com/chung6a8m/MyWHMS/commit/e1cff3527896942b06347a5fb3f6cfd848c056c6).

[Compare reviewed HEAD to merge](https://github.com/chung6a8m/MyWHMS/compare/7b72b1b74058bed6c1ba38693e12d64f7715c7cb...e1cff3527896942b06347a5fb3f6cfd848c056c6): one additional commit, zero changed files. This establishes content equivalence, not execution on main.

[Independent review round 2](https://github.com/chung6a8m/MyWHMS/pull/3#pullrequestreview-6214411058) reports both findings resolved. PR HEAD runs [foundation 47726429981](https://github.com/chung6a8m/MyWHMS/actions/runs/47726429981) and [vendor 47726429966](https://github.com/chung6a8m/MyWHMS/actions/runs/47726429966) passed 4/4 jobs.

## Rechecked PR raw receipts (not main-run evidence)

On 2026-12-07 the downloaded PR HEAD artifacts were reopened. Both runtime JSON receipts identify the reviewed HEAD and contain 37/37 passing assertions, zero errors, and passing status. Windows uses LocalDB 17.0.4025.3; Linux uses SQL Server 16.0.4305.5. Both build logs record 13 published ES modules and zero vendor paths across the four audits. Both machine settings receipts pass at the reviewed HEAD. The practice receipt identifies the reviewed HEAD, inputsMatchHead=true, expected baseline SQL error 51000, fresh/upgrade/repeat passed, 13 scaffold files, static permission wiring and build/types passed, 7/7 cleanup steps passed and no incomplete steps. The raw fault log records 3 passing scenarios. The earlier implementation evidence remains in [WHMS-00C-CI.md](WHMS-00C-CI.md).

| PR artifact ID | Raw file | SHA-256 |
|---|---|---|
| 16019752922 | foundation-practice.json | 8bdaecb86fca04b4487090c727f7d9b84a8e43ccf17459ec36b49dbe248f4be8 |
| 16019752922 | cleanup-faults.log | bb8620e6ae6f0f77bc91894a4719bb553767ba26eb277a90b122f4719ea901a7 |
| 16019752922 | practice.log | 79429a198ace55f198dbb7da8c59cc46c4d4075a22b08cbb6255896b490cb83f |
| 16020030984 | runtime-smoke.json (Windows) | 4673cb99b203eeb804b1eb2daf34aa521405422e3e074e3a8e2778f9590cf374 |
| 16019668975 | runtime-smoke.json (Linux) | c2a02ead4be35aa8c0ff29137d30a2334104078e226e91414b887e4e6bd5085e |
| 16019384250 | build-smoke.log (Windows) | 878bfe10f422cf7bb11aeab2d49314e57edd4d80f98d9adf69580a9778c0bc97 |
| 16019384250 | machine-settings.json (Windows) | 3e04e50cc3f0d4536ff9671da33613d880660bb54b09bbc14a649d883ca01c56 |
| 16019897079 | build-smoke.log (Linux) | e620d48eec47acb2c751529cdd00e81c7e8c4ca102971b0c76d7dc966995ddf3 |
| 16019897079 | machine-settings.json (Linux) | 878717b5b88fc7f0f1a529b0c79b90f5d5ddc0db46478eca6db0ec98ce9d6c7b |

## Historical main verification blocker at PR #3 merge

No push, workflow_dispatch, or pull_request runs were returned for the merge commit; combined status was empty. At that revision the foundation workflow had pull_request and workflow_dispatch triggers only, while G-VENDOR had pull_request only and checked out the PR-specific head SHA. The GitHub connection does not expose a dispatch action. Therefore no actual main CI or raw main evidence can be claimed for the merge commit.

The proposed follow-up adds main push triggers to both workflows, adds manual dispatch to G-VENDOR and uses the event commit SHA fallback for non-PR vendor runs. It leaves job names, scripts, runner matrices and acceptance tests unchanged. Review the follow-up independently before merging. Then verify the resulting main successor revision: both workflows, all four jobs, exact SHA in job logs and raw receipts, 00C-BOOT-01 through 04, 3 fault paths, 7 cleanup steps, 37 passing assertions per OS and build/vendor isolation. Record actual run/job/artifact IDs, environment and hashes; do not relabel PR artifacts as main artifacts. Only after that verification close WHMS-00C and record owner acceptance. No qualification of G-SEC, rollback or minimum production SQL Server is implied.

**Historical status at PR #3 merge: CI_VERIFIED, main verification NOT_VERIFIED.**

## Resolution and closeout

[PR #4](https://github.com/chung6a8m/MyWHMS/pull/4) resolved the trigger blocker and merged at `e167784e782948ee49aaa2e533c777655d5f03a8`. Main push jobs and raw evidence have now been independently verified. **WHMS-00C: CLOSED (2026-12-07)** with owner acceptance. See [WHMS-00C-MAIN.md](WHMS-00C-MAIN.md) for the actual main run IDs, test results, fingerprints and remaining gate limitations. The earlier PR receipts remain historical PR evidence only.
