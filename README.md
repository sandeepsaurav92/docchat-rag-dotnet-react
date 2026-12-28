# DocChat — Enterprise RAG System (.NET + React)

Chat with your documents. Upload PDFs, ask questions in plain English, and get
answers grounded **only** in your files — every answer carries citations
(document name, page number, matched snippet, similarity score).

**Live demo:** https://sandeepsaurav92.github.io/docchat-rag-dotnet-react/
— the React UI hosted free on GitHub Pages, connected to the live API.

**Live API:** https://docchat-api-htzu.onrender.com
([/health](https://docchat-api-htzu.onrender.com/health),
[/swagger](https://docchat-api-htzu.onrender.com/swagger)) — the ASP.NET Core
backend hosted free on Render. Note: the free tier sleeps when idle, so the
first request after a pause can take ~30–60 seconds to wake up. If the API is
unreachable, the UI falls back to demo mode (sample documents and answers).

Built with **ASP.NET Core 8**, **Semantic Kernel**, **Azure OpenAI** and
**React + TypeScript (Vite)**. It also runs with **zero API keys**: a local
hash-embedding + extractive-answer fallback keeps the full RAG pipeline
demonstrable anywhere.

## Screenshots

| Chat | Login | Admin |
|---|---|---|
| ![Chat](docs/screenshots/chat-page.png) | ![Login](docs/screenshots/login-page.png) | ![Admin](docs/screenshots/admin-page.png) |

## How RAG works here

```mermaid
flowchart LR
    U[Upload PDF / text] --> X[Extract text per page<br/>PdfPig]
    X --> C[Chunk with overlap<br/>900 chars / 150 overlap]
    C --> E[Embed each chunk<br/>Azure OpenAI or local fallback]
    E --> V[(Vector store<br/>in-memory, pgvector-ready)]
    Q[User question] --> QE[Embed question]
    QE --> V
    V -->|top-K chunks| SK[Semantic Kernel<br/>Azure OpenAI chat]
    SK --> A[Answer + citations<br/>document, page, snippet, score]
```

1. **Ingest** — text is extracted page by page, split into overlapping
   chunks, embedded, and indexed.
2. **Retrieve** — the question is embedded and cosine similarity finds the
   closest chunks.
3. **Generate** — Semantic Kernel prompts Azure OpenAI to answer *only* from
   the retrieved chunks, with citations, so the model cannot hallucinate
   facts outside your documents.

## Features

- Document upload (PDF/text), multiple documents, per-page citations
- Chat with streaming-style answers and source cards
- JWT authentication, chat history, admin usage dashboard
- Clean architecture: `DocChat.Core` (domain + interfaces),
  `DocChat.Infrastructure` (embeddings, vector store, Semantic Kernel),
  `DocChat.Api` (controllers), React frontend
- Unit tests for chunking, embeddings and the full ingest→ask pipeline
- Docker + docker-compose, GitHub Actions CI (backend build + tests, frontend build)

## Run it

Backend (no keys needed for demo mode):

```bash
dotnet run --project src/DocChat.Api   # http://localhost:5000, Swagger at /swagger
```

Frontend:

```bash
cd frontend
npm install
npm run dev                            # http://localhost:5173
```

Demo login: `demo@docchat.io` / `demo1234`

### Enable real Azure OpenAI

Set in `src/DocChat.Api/appsettings.json` (or environment variables
`AzureOpenAI__Endpoint`, `AzureOpenAI__ApiKey`):

```json
"AzureOpenAI": {
  "Endpoint": "https://<your-resource>.openai.azure.com",
  "ApiKey": "<your-key>",
  "ChatDeployment": "gpt-4o-mini",
  "EmbeddingDeployment": "text-embedding-3-small"
}
```

Or with Docker: `docker compose up --build`

## API

| Endpoint | Description |
|---|---|
| `POST /api/auth/login` | Get a JWT |
| `GET /api/documents` | List indexed documents |
| `POST /api/documents` | Upload + index a PDF/text file |
| `POST /api/chat` | Ask a question, get answer + citations |
| `GET /api/chat/history` | Previous questions and answers |
| `GET /api/admin/stats` | Documents, chunks, questions, top documents |
| `GET /health` | Health + whether Azure OpenAI is enabled |

## Design notes

- **Interfaces first**: `IEmbeddingService`, `IVectorStore`, `IAnswerService`
  let the in-memory store swap for pgvector / Azure AI Search and the local
  embedding fallback swap for Azure OpenAI without touching the pipeline.
- **Grounding prompt**: the model is instructed to answer only from retrieved
  sources and to say so when the answer is not in the documents.
- **Overlap chunking** prevents answers being lost at chunk boundaries.
