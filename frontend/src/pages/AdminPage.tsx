import { useEffect, useState } from 'react';
import { api, AdminStats } from '../api/client';

export default function AdminPage() {
  const [s, setS] = useState<AdminStats | null>(null);
  const [error, setError] = useState('');
  useEffect(() => { api.stats().then(setS).catch(e => setError(e.message)); }, []);
  if (error) return <p style={{ color: '#f87171' }}>{error}</p>;
  if (!s) return <p>Loading… (free API may take up to a minute to wake)</p>;
  return (
    <>
      <div className="hero"><h1>Admin <span>dashboard</span></h1><p>Usage across the knowledge base.</p></div>
      <div className="stats">
        {[['Documents', s.documents], ['Indexed chunks', s.chunks.toLocaleString()], ['Questions', s.questions], ['Active users', s.users]].map(([l, n]) => (
          <div className="stat" key={l as string}><div className="n">{n}</div><div className="l">{l}</div><div className="bar" /></div>
        ))}
      </div>
      <div className="card"><h3>🏆 Most-asked documents</h3>
        <table><thead><tr><th>Document</th><th>Questions</th></tr></thead>
          <tbody>{s.topDocuments.map(d => <tr key={d.name}><td>📄 {d.name}</td><td>{d.questions}</td></tr>)}</tbody></table>
      </div>
    </>
  );
}
