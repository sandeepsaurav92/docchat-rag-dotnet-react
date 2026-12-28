import React from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, NavLink, Route, Routes, useLocation } from 'react-router-dom';
import ChatPage from './pages/ChatPage';
import LoginPage from './pages/LoginPage';
import AdminPage from './pages/AdminPage';
import './styles.css';

function Shell() {
  const { pathname } = useLocation();
  if (pathname === '/login') return <Routes><Route path="/login" element={<LoginPage />} /></Routes>;
  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="logo"><div className="logo-mark">D</div>
          <div><b>DocChat</b><small>Enterprise RAG · .NET + React</small></div></div>
        <nav className="nav">
          <NavLink to="/" end>💬 Chat</NavLink>
          <NavLink to="/admin">📊 Admin stats</NavLink>
          <NavLink to="/login">🔐 Sign in</NavLink>
        </nav>
        <div className="side-card"><b>How it works</b>
          <p>Documents are chunked, embedded and indexed. Questions retrieve the closest chunks, and the AI answers only from them — with citations.</p></div>
      </aside>
      <main className="main">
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
