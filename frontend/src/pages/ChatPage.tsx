import { useEffect, useRef, useState } from 'react';
import { api, ChatMessage, DocItem } from '../api/client';


export default function ChatPage() {
  const [docs, setDocs] = useState<DocItem[]>([]);
  const [msgs, setMsgs] = useState<ChatMessage[]>([]);
  const [q, setQ] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const endRef = useRef<HTMLDivElement>(null);

  useEffect(() => { api.documents().then(setDocs).catch(e => setError(e.message)); }, []);
  useEffect(() => { endRef.current?.scrollIntoView({ behavior: 'smooth' }); }, [msgs, busy]);

  async function ask() {
    if (!q.trim() || busy) return;
    const question = q; setQ(''); setBusy(true);
    setMsgs(m => [...m, { id: crypto.randomUUID(), role: 'user', content: question }]);
    let answer: ChatMessage;
    try { answer = await api.ask(question); }
    catch (e) { setError(e instanceof Error ? e.message : 'Question failed.'); setBusy(false); return; }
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
    setError('');
    try { const doc = await api.upload(file); setDocs(d => [doc, ...d]); }
    catch (e) { setError(e instanceof Error ? e.message : 'Upload failed.'); }
  }

  async function onClearAll() {
    if (!window.confirm('Delete ALL documents, indexed chunks and messages? This cannot be undone.')) return;
    setError('');
    try { await api.clearAll(); setDocs([]); setMsgs([]); }
    catch (e) { setError(e instanceof Error ? e.message : 'Clear failed.'); }
  }

  async function onDeleteDoc(id: string, name: string) {
    if (!window.confirm(`Delete "${name}" and its indexed chunks?`)) return;
    setError('');
    try { await api.deleteDocument(id); setDocs(d => d.filter(x => x.id !== id)); }
    catch (e) { setError(e instanceof Error ? e.message : 'Delete failed.'); }
  }

  const totalChunks = docs.reduce((a, d) => a + d.chunks, 0);
  return (
    <>
      <div className="hero"><h1>Chat with your <span>documents</span></h1>
        <p>Upload PDFs, ask questions, get answers grounded in your files — with citations.</p></div>
      <div className="stats">
        {[['Documents', docs.length], ['Indexed chunks', totalChunks.toLocaleString()], ['Messages', msgs.length], ['API', 'Live']].map(([l, n]) => (
          <div className="stat" key={l as string}><div className="n">{n}</div><div className="l">{l}</div><div className="bar" /></div>
        ))}
      </div>
      {error && <p style={{ color: '#f87171' }}>{error}</p>}
      <div className="grid">
        <div className="card">
          <h3>📚 Knowledge base</h3>
          <button className="btn" style={{ background: '#dc2626', marginBottom: 8 }} onClick={onClearAll}>
            🗑️ Clear all (zero everything)</button>
          <label className="upload">⬆️ Drop a PDF or text file<br /><small>Chunked, embedded and indexed automatically</small>
            <input type="file" accept=".pdf,.txt,.md" hidden onChange={onUpload} /></label>
          <div style={{ marginTop: 8 }}>
            {docs.map(d => (
              <div className="doc" key={d.id}><div className="doc-ic">📄</div>
                <div><b>{d.name}</b><small>{d.pages} pages · {d.chunks} chunks · {d.uploadedAt}</small></div>
                <span className="badge">{d.status}</span>
                <button title={`Delete ${d.name}`} onClick={() => onDeleteDoc(d.id, d.name)}
                  style={{ background: 'transparent', border: 'none', cursor: 'pointer', fontSize: 16 }}>🗑️</button></div>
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
            {busy && <div className="typing">Searching your documents… (first request may take up to a minute while the free API wakes)</div>}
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
