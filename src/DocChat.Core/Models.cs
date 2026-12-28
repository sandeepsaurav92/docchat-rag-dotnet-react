namespace DocChat.Core;

// A document uploaded by a user (PDF or plain text).
public record DocumentInfo(Guid Id, string Name, int Pages, int Chunks, long SizeKb, DateTime UploadedAt, string Status);

// One chunk of text cut from a document. Page is kept so answers can cite it.
public record DocumentChunk(Guid Id, Guid DocumentId, string DocumentName, int Page, string Text, float[] Embedding);

// A retrieved chunk shown to the user as evidence for an answer.
public record Citation(string DocumentName, int Page, string Snippet, double Score);

// One chat exchange, kept for history and admin stats.
public record ChatExchange(Guid Id, string Question, string Answer, DateTime AskedAt, IReadOnlyList<Citation> Citations);

public record AdminStats(int Documents, int Chunks, int Questions, int Users, IReadOnlyList<TopDocument> TopDocuments);
public record TopDocument(string Name, int Questions);
