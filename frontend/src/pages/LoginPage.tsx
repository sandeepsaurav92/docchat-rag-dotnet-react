import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api/client';

export default function LoginPage() {
  const [email, setEmail] = useState('demo@docchat.io');
  const [password, setPassword] = useState('demo1234');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const nav = useNavigate();
  async function submit(e: React.FormEvent) {
    e.preventDefault(); setBusy(true); setError('');
    try {
      const { token } = await api.login(email, password);
      localStorage.setItem('docchat_token', token);
      nav('/');
    } catch (err) { setError(err instanceof Error ? err.message : 'Sign in failed.'); setBusy(false); }
  }
  return (
    <div className="login-wrap"><form className="login" onSubmit={submit}>
      <div className="logo-mark">D</div>
      <h1>Welcome to DocChat</h1>
      <p>Sign in to chat with your documents.</p>
      <label>Email</label>
      <input value={email} onChange={e => setEmail(e.target.value)} type="email" required />
      <label>Password</label>
      <input value={password} onChange={e => setPassword(e.target.value)} type="password" required />
      {error && <p style={{ color: '#f87171' }}>{error}</p>}
      <button className="btn" type="submit" disabled={busy}>{busy ? 'Signing in… (free API may take up to a minute to wake)' : 'Sign in'}</button>
      <p style={{ marginTop: 16, textAlign: 'center' }}>Demo account is pre-filled — just click Sign in.</p>
    </form></div>
  );
}
