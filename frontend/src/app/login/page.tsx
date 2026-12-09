'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';

type AuthResponse = {
  user: { id: string; fullName: string; phone: string; organization: string; role: string };
  token: string;
};

export default function LoginPage() {
  const router = useRouter();
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setMessage(''); setError(''); setLoading(true);
    try {
      const response = await fetch(`${API}/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ phone, password })
      });
      const result = await response.json();
      if (!response.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Login failed.');
      const data = result as AuthResponse;
      localStorage.setItem('busqueue_auth', JSON.stringify(data));
      setMessage('በተሳካ ሁኔታ ገብተዋል። በመሄድ ላይ…');
      router.push('/');
      router.refresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unexpected error.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="auth-shell">
      <div className="auth-card">
        <img src="/pb.jpg" alt="ወረፋ ሎጎ" className="auth-logo" />
        <h1>እንኳን ደህና መጡ</h1>
        <p className="muted">ለአውቶቡስ ወረፋ ለመቀላቀል ይግቡ።</p>
        <form onSubmit={handleSubmit}>
          <label>ስልክ ቁጥር
            <input required type="tel" value={phone} onChange={e => setPhone(e.target.value)} placeholder="ለምሳሌ 0912345678" autoComplete="tel" />
          </label>
          <label>የይለፍ ቃል
            <input required type="password" value={password} onChange={e => setPassword(e.target.value)} placeholder="የይለፍ ቃልዎ" autoComplete="current-password" />
          </label>
          <button disabled={loading}>{loading ? 'በመግባት ላይ…' : 'ግባ'}</button>
          {error && <p className="auth-error" role="alert">{error}</p>}
          {message && <p className="notice" role="status">{message}</p>}
        </form>
        <p className="auth-switch">መለያ የለዎትም? <Link href="/register">ይፍጠሩ</Link></p>
      </div>
    </main>
  );
}
