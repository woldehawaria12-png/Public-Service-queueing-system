'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';

type AuthResponse = {
  user: { id: string; fullName: string; phone: string; organization: string; role: string };
  token: string;
};

export default function RegisterPage() {
  const router = useRouter();
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [organization, setOrganization] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setMessage(''); setError('');
    if (password !== confirm) { setError('Passwords do not match.'); return; }
    setLoading(true);
    try {
      const response = await fetch(`${API}/auth/register`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ fullName, phone, password, organization })
      });
      const result = await response.json();
      if (!response.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Registration failed.');
      const data = result as AuthResponse;
      localStorage.setItem('busqueue_auth', JSON.stringify(data));
      setMessage('Account created. Redirecting…');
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
        <div className="brand auth-brand">🚌 <span>Bus Queue & Ticketing</span></div>
        <h1>Create account</h1>
        <p className="muted">Register as a passenger to join bus queues.</p>
        <form onSubmit={handleSubmit}>
          <label>Full name
            <input required value={fullName} onChange={e => setFullName(e.target.value)} placeholder="Your full name" autoComplete="name" />
          </label>
          <label>Phone number
            <input required type="tel" value={phone} onChange={e => setPhone(e.target.value)} placeholder="e.g. 0912345678" autoComplete="tel" />
          </label>
          <label>Organization <small className="field-hint">(optional)</small>
            <input value={organization} onChange={e => setOrganization(e.target.value)} placeholder="Company or organization" autoComplete="organization" />
          </label>
          <label>Password
            <input required type="password" minLength={8} value={password} onChange={e => setPassword(e.target.value)} placeholder="At least 8 characters" autoComplete="new-password" />
          </label>
          <label>Confirm password
            <input required type="password" minLength={8} value={confirm} onChange={e => setConfirm(e.target.value)} placeholder="Repeat your password" autoComplete="new-password" />
          </label>
          <button disabled={loading}>{loading ? 'Creating account…' : 'Create account'}</button>
          {error && <p className="auth-error" role="alert">{error}</p>}
          {message && <p className="notice" role="status">{message}</p>}
        </form>
        <p className="auth-switch">Already have an account? <Link href="/login">Sign in</Link></p>
      </div>
    </main>
  );
}
