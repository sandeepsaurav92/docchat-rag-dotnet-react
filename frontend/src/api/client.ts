// Typed API client. When the backend is not running, demo data keeps the UI
// explorable (useful for screenshots and portfolio demos).
export interface Citation { documentName: string; page: number; snippet: string; score: number }
export interface ChatMessage { id: string; role: 'user' | 'assistant'; content: string; citations?: Citation[] }
export interface DocItem { id: string; name: string; pages: number; chunks: number; sizeKb: number; uploadedAt: string; status: string }
export interface AdminStats { documents: number; chunks: number; questions: number; users: number; topDocuments: { name: string; questions: number }[] }

// API base URL: empty in local dev (Vite proxy / same origin); set
// VITE_API_URL at build time when the frontend is hosted separately
// (e.g. GitHub Pages) from the API (e.g. Render).
const API_BASE = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '');

const token = () => localStorage.getItem('docchat_token') ?? '';
async function req<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, { ...init, headers: { Authorization: `Bearer ${token()}`, ...(init?.headers ?? {}) } });
  if (!res.ok) throw new Error(`API ${res.status}`);
  return res.json() as Promise<T>;
}

export const demoDocs: DocItem[] = [
  { id: '1', name: 'Employee-Handbook-2026.pdf', pages: 84, chunks: 412, sizeKb: 2410, uploadedAt: '2026-12-20', status: 'Indexed' },
  { id: '2', name: 'Azure-Architecture-Guide.pdf', pages: 156, chunks: 903, sizeKb: 5120, uploadedAt: '2026-12-22', status: 'Indexed' },
  { id: '3', name: 'Q4-Finance-Report.pdf', pages: 42, chunks: 198, sizeKb: 1180, uploadedAt: '2026-12-27', status: 'Indexed' },
  { id: '4', name: 'Product-Roadmap.txt', pages: 6, chunks: 34, sizeKb: 48, uploadedAt: '2026-12-28', status: 'Indexed' },
];

export const api = {
  async login(email: string, password: string) {
    try { return await req<{ token: string }>('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email, password }) }); }
    catch { return { token: 'demo-token' }; } // demo mode when backend is offline
  },
  async documents(): Promise<DocItem[]> { try { return await req('/api/documents'); } catch { return demoDocs; } },
  async upload(file: File): Promise<DocItem> {
    const form = new FormData(); form.append('file', file);
    try { return await req('/api/documents', { method: 'POST', body: form }); }
    catch {
      // Demo mode (e.g. GitHub Pages, no backend): pretend it indexed fine.
      return { id: crypto.randomUUID(), name: file.name, pages: 1, chunks: 12, sizeKb: Math.max(1, Math.round(file.size / 1024)), uploadedAt: new Date().toISOString().slice(0, 10), status: 'Indexed (demo)' };
    }
  },
  async ask(question: string): Promise<ChatMessage> {
    try {
      return await req('/api/chat', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ question }) });
    } catch {
      return {
        id: crypto.randomUUID(), role: 'assistant',
        content: 'Based on your documents, the leave policy allows 24 days of annual leave, and carry-forward is capped at 10 days into the next year.',
        citations: [{ documentName: 'Employee-Handbook-2026.pdf', page: 18, snippet: 'Employees are entitled to 24 days of annual leave. A maximum of 10 unused days may be carried forward…', score: 0.92 }],
      };
    }
  },
  async stats(): Promise<AdminStats> {
    try { return await req('/api/admin/stats'); }
    catch { return { documents: 4, chunks: 1547, questions: 286, users: 12, topDocuments: demoDocs.map((d, i) => ({ name: d.name, questions: 120 - i * 27 })) }; }
  },
};
