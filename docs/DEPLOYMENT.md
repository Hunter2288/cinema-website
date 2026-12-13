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

### First administrator account

The first administrator is bootstrapped only when both `AdminAccount__Email` and `AdminAccount__Password` are configured in the API host's protected environment variables. The password must contain at least 12 characters. On startup, the API creates the account with the `Admin` role only if that email is unused; it never promotes or changes the password of an existing account. Set optional `AdminAccount__FirstName` and `AdminAccount__LastName` values for the profile name. After the first successful startup, remove the email and password bootstrap variables from the host. The administrator remains in the database and can invite other users from **Адмін-панель → Доступи та ролі**. Do not put these values in tracked `appsettings*.json` files.

In Production, the API sends the HSTS response header and redirects HTTP requests to HTTPS. Terminate TLS at the hosting provider and force HTTPS there as well. When the host forwards requests through a reverse proxy, configure forwarded-header handling for that trusted proxy before relying on HTTPS redirection; never trust forwarded headers from clients that can reach the app directly. Store `ConnectionStrings__Default` and the SMTP values above in the provider's protected runtime configuration (or .NET User Secrets for local development); do not put credentials in tracked `appsettings*.json` files. Set `Cors__AllowedOrigins` to a comma-separated list of exact frontend origins (for example, `https://frontend.example.com`) for the deployed environment. Staging intentionally has no default CORS origins until its frontend domain is configured.

Authentication endpoints also apply IP-based rate limits: 20 registration/login/password-reset submissions per minute and 5 password-reset requests per 10 minutes. The API returns HTTP 429 after a limit is reached. Behind a reverse proxy, configure forwarded headers only for the trusted proxy addresses so limits use the client IP without trusting spoofed forwarding headers.

Email requests are persisted in the SQL `EmailOutbox` table and delivered by a background worker. API responses that return `emailQueued: true` mean the message is safely queued, not yet delivered. Failed SMTP delivery retries with increasing delays up to six attempts, then the row is marked `Failed`; inspect `EmailOutbox.LastError`, application logs, and retry rows when diagnosing delivery. Apply the EF migration or `database/20261212_add_email_outbox.sql` before deploying the worker.

## SQL Server backup and restore

Run `database/backup_pokaz_tiney.ps1` on a machine that can connect to the SQL Server instance and whose SQL Server service account can write to the backup directory. The script creates a full backup with checksums, runs `RESTORE VERIFYONLY`, and removes only matching `.bak` files older than the configured retention period. The default is 30 days.

```powershell
.\database\backup_pokaz_tiney.ps1 -ServerInstance 'localhost\SQLEXPRESS' -BackupDirectory 'D:\PokazTineyBackups'
```

Schedule the script with Windows Task Scheduler at the cadence required by the deployment, and copy verified backups to a separate protected storage location. Keep database backups out of Git and restrict access because they contain account and order data.

To restore a copy without overwriting the source database, first inspect the backup's logical file names:

```powershell
sqlcmd -S 'localhost\SQLEXPRESS' -E -Q "RESTORE FILELISTONLY FROM DISK = N'D:\PokazTineyBackups\PokazTiney_20261212_020000.bak';"
```

Then pass the data and log logical names to `database/restore_pokaz_tiney_copy.ps1`. The script refuses to restore when its target database name already exists and restores under a new name so the copy can be checked independently.

Store connection strings and credentials only in the hosting provider's secret store or GitHub Environment secrets. Do not expose SQL Server publicly or commit secrets to the repository.

## Post-deployment checks and QA

After a staging deployment is actually configured and completed, QA should:

1. Confirm the deployed API responds and inspect its Swagger page at the staging API's `/swagger` route if Swagger is enabled for that environment.
2. Load the deployed frontend and confirm its API base URL, CORS behavior, and static assets are correct.
3. Exercise critical flows such as movie/session browsing, authentication, ticket holds or booking, and order handling against staging data.
4. Check API logs and database behavior for errors, record defects with reproducible steps, and retest fixes.
5. Record the build/revision tested and QA outcome. Do not describe a deployment or QA run as successful unless it was performed.

Automated tests that require SQL Server should use an isolated disposable test database or a dedicated CI SQL Server service with test-only credentials. They should never point at production or a developer's local database. No such database service is configured by the current CI workflow.
