# Deployment and change-flow diagram

The diagram shows the intended path from a local change to QA. The staging host and automatic deployment are **not configured** in this repository; that step is shown as a planned/manual handoff.

```mermaid
flowchart LR
    Dev[Developer] --> Local[Git local repository]
    Local -->|push| GH[GitHub repository]

    subgraph Branches[GitHub branches]
        Main[main]
        Lab[lab/devops-workflow]
        Feature[feature/* branches]
    end

    GH --> Main
    GH --> Lab
    GH --> Feature
    Feature -->|Pull Request| PR[Pull Request to main]
    Lab -->|Pull Request when ready| PR
    PR --> CI[GitHub Actions CI<br/>.NET 10 restore and Release build<br/>tests when present]
    CI -->|checks pass and review approves| Main
    Main -->|planned/manual deployment after host setup| Stage[Staging environment<br/>hosting not configured]

    subgraph Runtime[Staging application components - planned]
        Frontend[Frontend<br/>HTML, CSS, JavaScript]
        API[ASP.NET Core API<br/>Swagger]
        DB[(SQL Server database)]
        Frontend -->|HTTP API requests| API
        API --> DB
    end

    Stage -. hosts when configured .-> Frontend
    Stage -. hosts when configured .-> API
    QA[QA] -->|checks deployed frontend and API| Stage
```
