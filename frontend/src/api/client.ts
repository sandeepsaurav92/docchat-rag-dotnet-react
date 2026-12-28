// Typed API client. No silent demo fallback: failures surface as real
// errors so the live site never pretends to work when it does not.
export interface Citation { documentName: string; page: number; snippet: string; score: number }
export interface ChatMessage { id: string; role: 'user' | 'assistant'; content: string; citations?: Citation[] }
export interface DocItem { id: string; name: string; pages: number; chunks: number; sizeKb: number; uploadedAt: string; status: string }
export interface AdminStats { documents: number; chunks: number; questions: number; users: number; topDocuments: { name: string; questions: number }[] }

const API_BASE = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '');
export const isLoggedIn = () => { const t = localStorage.getItem('docchat_token'); return !!t && t !== 'demo-token'; };
const token = () => localStorage.getItem('docchat_token') ?? '';

// 90s timeout: the free Render backend sleeps when idle and can take
// 30-60s to wake on the first request.
async function req<T>(path: string, init?: RequestInit): Promise<T> {
  const ctrl = new AbortController();
  const timer = setTimeout(() => ctrl.abort(), 90_000);
  let res: Response;
  try {
    res = await fetch(`${API_BASE}${path}`, { ...init, signal: ctrl.signal,
      headers: { Authorization: `Bearer ${token()}`, ...(init?.headers ?? {}) } });
  } catch (e) {
    throw new Error(ctrl.signal.aborted
      ? 'The API did not respond in 90 seconds. It may still be waking up — please try again.'
      : 'Could not reach the API. Check your connection and try again.');
  } finally { clearTimeout(timer); }
  if (res.status === 401) { localStorage.removeItem('docchat_token'); throw new Error('Session expired or not signed in. Please sign in again.'); }
  if (!res.ok) {
    // Surface the API's own error message when it sends one (e.g. 422
    // "no extractable text in this PDF") instead of a generic failure.
    let message = '';
    try { message = (await res.clone().json())?.message ?? ''; } catch { /* non-JSON error body */ }
    throw new Error(message || `API error ${res.status}. Please try again.`);
  }
  return res.json() as Promise<T>;
}

export const api = {
  login: (email: string, password: string) =>
    req<{ token: string }>('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email, password }) }),
  documents: (): Promise<DocItem[]> => req('/api/documents'),
  upload: (file: File): Promise<DocItem> => {
    const form = new FormData(); form.append('file', file);
    return req('/api/documents', { method: 'POST', body: form });
  },
  ask: (question: string): Promise<ChatMessage> =>
    req('/api/chat', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ question }) }),
  deleteDocument: (id: string): Promise<{ message: string }> =>
    req(`/api/documents/${id}`, { method: 'DELETE' }),
  clearAll: (): Promise<{ message: string }> =>
    req('/api/documents', { method: 'DELETE' }),
  stats: (): Promise<AdminStats> => req('/api/admin/stats'),
};
