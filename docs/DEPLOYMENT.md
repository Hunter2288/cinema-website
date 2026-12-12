# CI, staging, and QA

## Environments

- **Local** is for development. The ASP.NET Core API is configured for `http://localhost:5289`; Swagger is available at `/swagger` in Development. The frontend is static HTML, CSS, and JavaScript in `frontend/` and can be opened through a local static-file server such as VS Code Live Server. Its API URL is configured in `frontend/config.js`; set `window.APP_CONFIG.apiBaseUrl` to the deployed API base URL when hosting the frontend. Add the frontend origin to the API's `Cors:AllowedOrigins` configuration. The API uses SQL Server; local connection settings belong in .NET User Secrets or another untracked local configuration source.
- **Staging** is a planned pre-production environment for validating an integrated build. This repository does not currently configure a hosting provider, staging URL, deployment workflow, or staging database. No staging deployment is implied by the CI workflow.

## Change flow

1. Develop locally on a feature branch and open a Pull Request.
2. GitHub Actions runs on pushes to `main` and `lab/devops-workflow`, and on Pull Requests targeting `main`.
3. CI installs the .NET 10 SDK, restores `pokaz-tiney-main/PokazTiney.slnx`, and builds it in Release. It runs tests when test projects are present. The current repository has no test project, so CI reports that test execution was skipped; build success alone is not a test pass.
4. Reviewers check the change and the CI result before merging.
5. Once a staging host and deployment process are selected, deploy the reviewed `main` build to staging. Until then, deployment is a manual project setup step and must not be reported as completed.

## Staging setup required

Before a real deployment can be configured, the team needs to select and document:

- a hosting provider and staging environment URL;
- how the API and static frontend will be hosted, including the frontend's API base URL and the API's allowed CORS origins;
- a private SQL Server instance reachable from the API, with a staging-only database and migration/seed procedure;
- secure GitHub Environment secrets or provider-managed identity for deployment and runtime configuration;
- a deployment trigger (for example, a reviewed merge to `main` or a manually approved deployment) and rollback procedure.

To send manager decision and password reset emails, configure `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__FromAddress`, and optionally `Email__EnableSsl` in the runtime secret store. Set `Email__FrontendBaseUrl` to the hosted frontend URL for password reset links. The manager API returns `emailQueued: false` and logs an error if a message cannot be saved to the outbox.

Email requests are persisted in the SQL `EmailOutbox` table and delivered by a background worker. API responses that return `emailQueued: true` mean the message is safely queued, not yet delivered. Failed SMTP delivery retries with increasing delays up to six attempts, then the row is marked `Failed`; inspect `EmailOutbox.LastError`, application logs, and retry rows when diagnosing delivery. Apply the EF migration or `database/20261212_add_email_outbox.sql` before deploying the worker.

Store connection strings and credentials only in the hosting provider's secret store or GitHub Environment secrets. Do not expose SQL Server publicly or commit secrets to the repository.

## Post-deployment checks and QA

After a staging deployment is actually configured and completed, QA should:

1. Confirm the deployed API responds and inspect its Swagger page at the staging API's `/swagger` route if Swagger is enabled for that environment.
2. Load the deployed frontend and confirm its API base URL, CORS behavior, and static assets are correct.
3. Exercise critical flows such as movie/session browsing, authentication, ticket holds or booking, and order handling against staging data.
4. Check API logs and database behavior for errors, record defects with reproducible steps, and retest fixes.
5. Record the build/revision tested and QA outcome. Do not describe a deployment or QA run as successful unless it was performed.

Automated tests that require SQL Server should use an isolated disposable test database or a dedicated CI SQL Server service with test-only credentials. They should never point at production or a developer's local database. No such database service is configured by the current CI workflow.
