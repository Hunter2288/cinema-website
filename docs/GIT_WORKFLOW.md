# Git workflow

## Branches

- `main` is the stable branch. Changes enter it through a reviewed Pull Request.
- `lab/devops-workflow` is the dedicated branch for this DevOps workflow lab. It is based on the current `main` commit and is also used to demonstrate CI.
- Feature and fix branches are short-lived branches created from the latest `main` (or from `lab/devops-workflow` when the work belongs to this lab).

Use lowercase names with a type and a short description. Include the Jira key when one exists:

```text
feature/PROJ-123-seat-selection
fix/PROJ-124-ticket-validation
docs/PROJ-125-api-setup
```

## Start work

```bash
git switch main
git pull --ff-only origin main
git switch -c feature/PROJ-123-seat-selection
```

For work that belongs to this lab, start from its branch:

```bash
git switch lab/devops-workflow
git pull --ff-only origin lab/devops-workflow
git switch -c docs/PROJ-125-api-setup
```

## Commits

Write a short imperative subject using a consistent prefix. Add a Jira issue key when applicable.

```text
feat: add seat selection
fix: prevent duplicate ticket booking
docs: describe local API setup
ci: configure .NET 10 workflow
```

Commit only the files for the current change:

```bash
git status
git add docs/GIT_WORKFLOW.md
git commit -m "docs: describe Git workflow"
```

## Pull Request and review

1. Push the feature branch and open a Pull Request targeting `main` (or `lab/devops-workflow` for a feature that is explicitly part of this lab).
2. Put the purpose, key changes, verification performed, and any deployment or database impact in the PR description. Include the Jira key in the title or description when applicable.
3. Wait for the required CI checks. For this repository, CI restores and builds `pokaz-tiney-main/PokazTiney.slnx`; it runs test projects if any are present.
4. Ask a teammate for code review. Resolve comments and keep the PR focused.
5. Merge only after the required reviews and CI checks pass. Use the merge strategy selected by the repository maintainers.

After merge, update `main` locally and delete the completed branch:

```bash
git switch main
git pull --ff-only origin main
git branch -d feature/PROJ-123-seat-selection
git push origin --delete feature/PROJ-123-seat-selection
```

Delete a remote branch only after confirming its PR has merged and the branch is no longer needed. Keep `lab/devops-workflow` while it is being used for the lab or its review.
