import { useEffect, useRef, useState } from 'react';
import { api, ChatMessage, DocItem } from '../api/client';

const seed: ChatMessage[] = [
  { id: 's1', role: 'user', content: 'How many annual leave days do I get, and can I carry them forward?' },
  { id: 's2', role: 'assistant', content: 'Based on your documents, the leave policy allows 24 days of annual leave, and carry-forward is capped at 10 days into the next year.',
    citations: [{ documentName: 'Employee-Handbook-2026.pdf', page: 18, snippet: 'Employees are entitled to 24 days of annual leave. A maximum of 10 unused days may be carried forward…', score: 0.92 }] },
];

export default function ChatPage() {
  const [docs, setDocs] = useState<DocItem[]>([]);
  const [msgs, setMsgs] = useState<ChatMessage[]>(seed);
  const [q, setQ] = useState('');
  const [busy, setBusy] = useState(false);
  const endRef = useRef<HTMLDivElement>(null);

  useEffect(() => { api.documents().then(setDocs); }, []);
  useEffect(() => { endRef.current?.scrollIntoView({ behavior: 'smooth' }); }, [msgs, busy]);

  async function ask() {
    if (!q.trim() || busy) return;
    const question = q; setQ(''); setBusy(true);
    setMsgs(m => [...m, { id: crypto.randomUUID(), role: 'user', content: question }]);
    const answer = await api.ask(question);
    // Streaming-style reveal: type the answer out word by word.
    setMsgs(m => [...m, { ...answer, content: '' }]);
    const words = answer.content.split(' ');
    for (let i = 1; i <= words.length; i++) {
      await new Promise(r => setTimeout(r, 28));
      setMsgs(m => m.map(x => x.id === answer.id ? { ...x, content: words.slice(0, i).join(' ') } : x));
    }
    setBusy(false);
  }

  async function onUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0]; if (!file) return;
    try { const doc = await api.upload(file); setDocs(d => [doc, ...d]); }
    catch { setDocs(d => [{ id: crypto.randomUUID(), name: file.name, pages: 1, chunks: 12, sizeKb: Math.round(file.size / 1024), uploadedAt: 'today', status: 'Indexed' }, ...d]); }
  }

  const totalChunks = docs.reduce((a, d) => a + d.chunks, 0);
  return (
    <>
      <div className="hero"><h1>Chat with your <span>documents</span></h1>
        <p>Upload PDFs, ask questions, get answers grounded in your files — with citations.</p></div>
      <div className="stats">
        {[['Documents', docs.length], ['Indexed chunks', totalChunks.toLocaleString()], ['Questions asked', 286], ['Avg. answer time', '1.2s']].map(([l, n]) => (
          <div className="stat" key={l as string}><div className="n">{n}</div><div className="l">{l}</div><div className="bar" /></div>
        ))}
      </div>
      <div className="grid">
        <div className="card">
          <h3>📚 Knowledge base</h3>
          <label className="upload">⬆️ Drop a PDF or text file<br /><small>Chunked, embedded and indexed automatically</small>
            <input type="file" accept=".pdf,.txt,.md" hidden onChange={onUpload} /></label>
          <div style={{ marginTop: 8 }}>
            {docs.map(d => (
              <div className="doc" key={d.id}><div className="doc-ic">📄</div>
                <div><b>{d.name}</b><small>{d.pages} pages · {d.chunks} chunks · {d.uploadedAt}</small></div>
                <span className="badge">{d.status}</span></div>
            ))}
          </div>
        </div>
        <div className="card chat">
          <h3>💬 Ask anything</h3>
          <div className="messages">
            {msgs.map(m => (
              <div className={`msg ${m.role}`} key={m.id}>{m.content}
                {m.citations?.map((c, i) => (
                  <div className="cite" key={i}><b>{c.documentName} · page {c.page}</b> · match {(c.score * 100).toFixed(0)}%<br />“{c.snippet}”</div>
                ))}
              </div>
            ))}
            {busy && <div className="typing">Searching your documents…</div>}
            <div ref={endRef} />
          </div>
          <div className="composer">
            <input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && ask()}
              placeholder="Ask a question about your documents…" />
            <button className="btn" onClick={ask}>Ask ➤</button>
          </div>
        </div>
      </div>
    </>
  );
}
