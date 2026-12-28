import React from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Navigate, NavLink, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import { isLoggedIn } from './api/client';
import ChatPage from './pages/ChatPage';
import LoginPage from './pages/LoginPage';
import AdminPage from './pages/AdminPage';
import './styles.css';

function Shell() {
  const { pathname } = useLocation();
  const nav = useNavigate();
  if (pathname === '/login') return <Routes><Route path="/login" element={<LoginPage />} /></Routes>;
  if (!isLoggedIn()) return <Navigate to="/login" replace />;
  const signOut = () => { localStorage.removeItem('docchat_token'); nav('/login'); };
  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="logo"><div className="logo-mark">D</div>
          <div><b>DocChat</b><small>Enterprise RAG · .NET + React</small></div></div>
        <nav className="nav">
          <NavLink to="/" end>💬 Chat</NavLink>
          <NavLink to="/admin">📊 Admin stats</NavLink>
          <button type="button" className="nav-signout" onClick={signOut}>🔐 Sign out</button>
        </nav>
        <div className="side-card"><b>How it works</b>
          <p>Documents are chunked, embedded and indexed. Questions retrieve the closest chunks, and the AI answers only from them — with citations.</p></div>
      </aside>
      <main className="main">
        <header className="topbar">
          <span className="topbar-brand">DocChat</span>
          <button type="button" className="signout-btn" onClick={signOut}>🔐 Sign out</button>
        </header>
        <Routes>
          <Route path="/" element={<ChatPage />} />
          <Route path="/admin" element={<AdminPage />} />
        </Routes>
      </main>
    </div>
  );
}

createRoot(document.getElementById('root')!).render(
  <React.StrictMode><BrowserRouter basename={import.meta.env.BASE_URL.replace(/\/$/, '') || undefined}><Shell /></BrowserRouter></React.StrictMode>,
);
