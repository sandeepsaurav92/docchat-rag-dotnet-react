import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api/client';

export default function LoginPage() {
  const [email, setEmail] = useState('demo@docchat.io');
  const [password, setPassword] = useState('demo1234');
  const nav = useNavigate();
  async function submit(e: React.FormEvent) {
    e.preventDefault();
    const { token } = await api.login(email, password);
    localStorage.setItem('docchat_token', token);
    nav('/');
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
      <button className="btn" type="submit">Sign in</button>
      <p style={{ marginTop: 16, textAlign: 'center' }}>Demo account is pre-filled — just click Sign in.</p>
    </form></div>
  );
}
