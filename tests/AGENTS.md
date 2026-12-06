# Testing

See ../docs/engineering/TESTING_CI_POLICY.md and ../docs/acceptance/ACCEPTANCE_GATES.md. Use real SQL for persistence, independent expected arithmetic/oracle, isolated DB, deterministic fixtures, raw evidence tied to SHA. Test rollback/concurrency/retry/security; do not silently skip. No production data. Test project not yet generated.
