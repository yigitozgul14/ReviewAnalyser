# ReviewAnalyser

**Paste an App Store link and see what users complain about.**

ReviewAnalyser fetches the newest reviews of any app, sorts them into ten problem categories with an AI model that runs on your own computer, and shows how common each problem is, together with the reviews behind every number. No review is sent to a cloud AI service and no API key is needed.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/report-dark.png">
  <img alt="The report for Pokémon GO: a bar for each problem category. Bugs and crashes (23%) and pricing (22.6%) are the most common." src="docs/images/report-light.png">
</picture>

## Features

- **Any app:** your own or a competitor's, straight from the App Store
- **Ten categories:** bugs, performance, login, pricing, usability, customer support, data sync, AI quality, missing features and ads; one review can have several
- **Checkable numbers:** every category opens to show its reviews, and categories the model recognises poorly are marked
- **Version comparison:** which problems grew or shrank between two app versions (API only)
- **Background classification:** imports return at once and nothing is lost if the AI model or the application stops

## Quick start

You only need [Docker](https://www.docker.com/). No graphics card is required.

1. Start everything:

   ```
   git clone https://github.com/yigitozgul14/ReviewAnalyser.git
   cd ReviewAnalyser
   docker compose up -d --build
   ```

2. Open <http://localhost:8080>, paste an App Store link and press **Analyze**.

The first start downloads about 1 GB, including the AI model (640 MB). You can import reviews meanwhile; they are classified as soon as the model is ready. The page shows the progress.

### Faster with a graphics card (optional)

By default the model runs on the processor. On Windows with an NVIDIA graphics card, [Foundry Local](https://learn.microsoft.com/azure/ai-foundry/foundry-local/) can run it instead:

| | Processor (default) | Foundry Local |
|---|---|---|
| Needs | Docker | Docker, Windows, NVIDIA graphics card, Foundry Local |
| 140 reviews | about 1 minute | about 1 second |
| F1 on the test reviews | 0.71 | 0.72 |

Both were measured on a computer with 12 processor threads and an RTX 3050 (4 GB). To use Foundry, start it first and then the application with the second Compose file:

```
foundry server start --port 5273
foundry model load qwen3-embedding-0.6b
docker compose down
docker compose -f compose.yaml -f compose.foundry.yaml up -d --build
```

If Foundry uses another port, set `FOUNDRY_BASE_URL`, for example `http://host.docker.internal:6000`. The two variants of the model do not always decide the same, so after switching, all stored reviews are classified again.

## How it works

```mermaid
flowchart LR
    Store[App Store feed] --> Import
    Csv[CSV file] --> Import
    Import -->|pending reviews| Db[(PostgreSQL)]
    Import -.->|signal| Worker[Background worker]
    Db <--> Worker
    Worker <-->|text / vector| Model[Qwen3 embedding model]
    Db --> Report[Reports and web page]
```

1. An import saves new reviews as *pending* and wakes the background worker.
2. The worker turns each review into a vector with the Qwen3 embedding model.
3. The vector and a set of keyword rules go into one logistic regression per category, calculated in .NET.
4. Reports only count what is stored, so reading them needs no AI call.

The database is the queue: a review stays pending until it is classified, even if the application restarts.

### Accuracy

| Method | F1 on 140 reviews from 47 unseen apps |
|---|---|
| **Embedding, rules and logistic regression** | **0.72** (0.71 on the processor) |
| Keyword rules alone | 0.61 |

The classifier was trained on 380 reviews labelled by Claude. The test reviews were labelled before the model's answers were seen.

The method was chosen in an earlier comparison (240 training and 140 test reviews, no app in both):

| Method | F1 |
|---|---|
| **Embedding, rules and logistic regression** | **0.71** |
| Embedding and logistic regression | 0.64 |
| Keyword rules alone | 0.62 |
| Phi-3.5 language model | 0.57 |
| TF-IDF and logistic regression | 0.49 |

### Limits

- **English reviews only.** In the test, the few reviews in other languages were classified poorly.
- **One to three stars by default.** The model was trained and measured only on those; in happy reviews it can mistake praise ("I saved so much money") for a complaint. All ratings can be shown on request.
- **The newest 500 reviews per country** at most, because Apple's public feed offers no more.

## Architecture

Clean Architecture on .NET 10 with Minimal API, EF Core and PostgreSQL:

| Project | Responsibility |
|---|---|
| `ReviewAnalysis.Domain` | Reviews, categories and the allowed status changes; depends on nothing |
| `ReviewAnalysis.Application` | One handler per use case and the interfaces they need |
| `ReviewAnalysis.Infrastructure` | PostgreSQL, App Store and CSV sources, clients for the two model servers, classifier, background worker |
| `ReviewAnalysis.Api` | Endpoints and the web page (plain HTML, CSS and JavaScript) |

Patterns are used only where the project needs them:

| Pattern | Where | Why |
|---|---|---|
| Adapter | `IReviewSource` | The App Store feed and the CSV file become the same kind of record |
| Adapter | `IEmbeddingService` | Reviews can be classified with llama.cpp on the processor or Foundry on the graphics card |
| Factory | `IReviewSourceFactory` | The App Store source depends on the app and country in the request |
| Strategy | `ICategoryClassifier` | The classification method can change without touching the rest |
| State | `Review.Status` | Only valid changes between pending, classified and failed are possible |
| CQRS | Command and query handlers | Imports and reports have different needs |

## API

| Endpoint | Purpose |
|---|---|
| `POST /api/imports/app-store` | Import an app: `{"app": "<link or id>", "country": "us"}` |
| `POST /api/imports` | Import the CSV file `data/reviews.csv` |
| `GET /api/status` | Pending, classified and failed counts, model version, which server runs the model and whether it can answer |
| `GET /api/apps` | All apps with their ids |
| `GET /api/apps/{id}/report?version=&from=&to=&maxRating=` | Count, percentage and three example reviews per category; `from` and `to` are dates (`2026-12-01`) |
| `GET /api/apps/{id}/versions/compare?from=&to=&maxRating=` | Change of each category between two versions; `from` and `to` are versions |
| `GET /api/apps/{id}/reviews?category=&version=&maxRating=&page=&pageSize=` | The reviews themselves, newest first |

Example in PowerShell:

```powershell
Invoke-RestMethod -Method Post http://localhost:8080/api/imports/app-store -ContentType "application/json" -Body '{"app":"https://apps.apple.com/us/app/id577767592","country":"us"}'
```

Use the `appId` of the answer in the report addresses. Reviews that are already stored are skipped, so every import can be repeated. `maxRating` is 3 by default in the report and the comparison; `maxRating=5` includes all reviews.

## Development

Requires the .NET 10 SDK and Docker; the integration tests start their own PostgreSQL container. The tests need neither the AI model nor the App Store.

```
dotnet build ReviewAnalysis.sln
dotnet test ReviewAnalysis.sln
```

To run the API outside Docker, start only the database (port 5433) and the model (port 5290). The API then uses its own database, `review_analysis_dev`, so it does not touch the reviews of the application in Docker. Migrations are applied when the API starts. For Foundry, set `Embedding__Server` to `Foundry` and `Embedding__BaseUrl` to its address.

```
docker compose up -d db embeddings
dotnet run --project src/ReviewAnalysis.Api
```

To add a migration after changing the entities:

```
dotnet tool restore
dotnet ef migrations add <Name> -p src/ReviewAnalysis.Infrastructure -s src/ReviewAnalysis.Api -o Persistence/Migrations
```

| Folder | Contents |
|---|---|
| `src/`, `tests/` | The application and its tests |
| `validation/olcum/` | Python scripts that chose, trained and measured the classifier |
| `validation/veri/model.json` | The trained classifier |
| `validation/ReviewAnalysis.ParityCheck/` | Check that .NET and Python make the same decisions (140 of 140 reviews) |
| `validation/ReviewAnalysis.ClusteringTrial/` | An abandoned clustering trial |

## Data

The classifier was trained and measured on reviews from the MIT-licensed Hugging Face dataset [`ForgeCrawl/ios-saas-ai-app-reviews-20k-dec-2026`](https://huggingface.co/datasets/ForgeCrawl/ios-saas-ai-app-reviews-20k-dec-2026). Review texts are not part of this repository, and the names of reviewers are never stored.

## License

[MIT](LICENSE)
