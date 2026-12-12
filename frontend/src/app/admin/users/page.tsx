'use client';

import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
type AdminUser = { id: string; fullName: string; phone: string; organization: string; role: string; status: string; createdAt: string };

const emptySupervisor = { fullName: '', phone: '', password: '', organization: '', role: 'SUPERVISOR' };
const STAFF_ROLE_OPTIONS = [
  { value: 'SUPERVISOR', label: 'ተቆጣጣሪ' },
  { value: 'DRIVER', label: 'ሾፌር' },
  { value: 'COMPLAINTS_OFFICER', label: 'የቅሬታ ኦፊሰር' },
  { value: 'COMPLAINTS_MANAGER', label: 'የቅሬታ ሥራ አስኪያጅ' },
  { value: 'ORG_HEAD', label: 'የተቋም ሀላፊ' }
];
const ROLE_LABEL: Record<string, string> = {
  ADMIN: 'አስተዳዳሪ', SUPERVISOR: 'ተቆጣጣሪ', PASSENGER: 'ተሳፋሪ', DRIVER: 'ሾፌር',
  COMPLAINTS_OFFICER: 'የቅሬታ ኦፊሰር', COMPLAINTS_MANAGER: 'የቅሬታ ሥራ አስኪያጅ', ORG_HEAD: 'የተቋም ሀላፊ'
};
const emptyReset = { userId: '', newPassword: '' };

export default function AdminUsersPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [supervisor, setSupervisor] = useState(emptySupervisor);
  const [reset, setReset] = useState(emptyReset);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState('');

  const headers = useCallback((token: string) => ({ 'Content-Type': 'application/json', Authorization: `Bearer ${token}` }), []);

  const loadUsers = useCallback(async (token: string) => {
    try {
      const res = await fetch(`${API}/admin/users`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) { setUsers(await res.json()); setError(''); }
      else if (res.status === 403) setError('ይህ ገጽ ለአስተዳዳሪዎች ብቻ ነው — እባክዎ በአስተዳዳሪ መለያ ይግቡ።');
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'ADMIN') { router.replace('/'); return; }
      // Verify the role against the server — localStorage sessions can be stale.
      fetch(`${API}/auth/me`, { headers: { Authorization: `Bearer ${data.token}` } })
        .then(res => res.ok ? res.json() : null)
        .then(me => {
          if (!me || me.role !== 'ADMIN') {
            const fresh = { ...data, user: { ...data.user, role: me?.role ?? data.user.role } };
            localStorage.setItem(AUTH_KEY, JSON.stringify(fresh));
            router.replace('/');
            return;
          }
          setSession(data);
          void loadUsers(data.token);
        })
        .catch(() => { setSession(data); void loadUsers(data.token); });
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router, loadUsers]);

  function notify(kind: 'ok' | 'err', text: string) {
    if (kind === 'ok') { setMessage(text); setError(''); } else { setError(text); setMessage(''); }
  }

  async function submit(path: string, body: unknown, key: string, okText: string, onDone?: () => void) {
    if (!session) return;
    setLoading(key); notify('ok', '');
    try {
      const res = await fetch(`${API}${path}`, { method: 'POST', headers: headers(session.token), body: JSON.stringify(body) });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Request failed.');
      notify('ok', okText);
      onDone?.();
    } catch (err) {
      notify('err', err instanceof Error ? err.message : 'Unexpected error.');
    } finally {
      setLoading('');
    }
  }

  async function resetUserPassword(user: AdminUser) {
    const newPassword = window.prompt(`${user.fullName} የሚለውን አዲስ የይለፍ ቃል ያስገቡ (ቢያንስ 8 ቁምፊዎች):`);
    if (!newPassword) return;
    if (newPassword.length < 8) { notify('err', 'የይለፍ ቃሉ ቢያንስ 8 ቁምፊዎች መሆን አለበት።'); return; }
    await submit('/admin/users/reset-password', { userId: user.id, newPassword }, `reset-${user.id}`, `${user.fullName} የይለፍ ቃሉ ተዘምኗል።`);
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.push('/login');
  }

  if (!checked || !session) return null;

  return (
    <AppShell user={session.user} onLogout={logout}>
      <section className="grid">
        <form className="panel" onSubmit={e => { e.preventDefault(); void submit('/admin/users', supervisor, 'supervisor', 'የሰራተኛ መለያ ተፈጥሯል።', async () => { setSupervisor(emptySupervisor); await loadUsers(session.token); }); }}>
          <h2>ሰራተኛ ፍጠር</h2>
          <p className="muted">ተቆጣጣሪዎች፣ ሾፈሮች እና የቅሬታ ሰራተኞችን ይፍጠሩ።</p>
          <label>ሙሉ ስም<input required value={supervisor.fullName} onChange={e => setSupervisor({ ...supervisor, fullName: e.target.value })} /></label>
          <label>ስልክ<input required type="tel" value={supervisor.phone} onChange={e => setSupervisor({ ...supervisor, phone: e.target.value })} /></label>
          <label>ድርጅት<input value={supervisor.organization} onChange={e => setSupervisor({ ...supervisor, organization: e.target.value })} /></label>
          <label>ሚና
            <select value={supervisor.role} onChange={e => setSupervisor({ ...supervisor, role: e.target.value })}>
              {STAFF_ROLE_OPTIONS.map(r => <option key={r.value} value={r.value}>{r.label}</option>)}
            </select>
          </label>
          <label>የይለፍ ቃል<input required type="password" minLength={8} value={supervisor.password} onChange={e => setSupervisor({ ...supervisor, password: e.target.value })} /></label>
          <button disabled={loading === 'supervisor'}>{loading === 'supervisor' ? 'በመፍጠር ላይ…' : 'ሰራተኛ ፍጠር'}</button>
        </form>

        <form className="panel" onSubmit={e => { e.preventDefault(); void submit('/admin/users/reset-password', reset, 'reset', 'የይለፍ ቃሉ በተሳካ ሁኔታ ተዘምኗል።', async () => { setReset(emptyReset); await loadUsers(session.token); }); }}>
          <h2>የይለፍ ቃል አድስ</h2>
          <p className="muted">ለማንኛውም ተጠቃሚ አዲስ የይለፍ ቃል ያስገቡ።</p>
          <label>ተጠቃሚ
            <select required value={reset.userId} onChange={e => setReset({ ...reset, userId: e.target.value })}>
              <option value="">ተጠቃሚ ይምረጡ</option>
              {users.map(u => <option key={u.id} value={u.id}>{u.fullName} — {u.phone} ({u.role})</option>)}
            </select>
          </label>
          <label>አዲስ የይለፍ ቃል<input required type="password" minLength={8} value={reset.newPassword} onChange={e => setReset({ ...reset, newPassword: e.target.value })} /></label>
          <button disabled={loading === 'reset' || !reset.userId}>{loading === 'reset' ? 'በማድሰስ ላይ…' : 'የይለፍ ቃል አድስ'}</button>
        </form>
      </section>

      {message && <p className="notice" role="status">{message}</p>}
      {error && <p className="auth-error" role="alert">{error}</p>}

      <section className="panel">
        <div className="section-heading"><div><h2>ሁሉም ተጠቃሚዎች</h2><p className="muted">{users.length} መለያዎች</p></div>
          <button className="light" type="button" onClick={() => session && void loadUsers(session.token)}>አድስ</button></div>
        {users.length ? (
          <ol className="queue-list users-list">
            {users.map(u => (
              <li key={u.id}>
                <b>{ROLE_LABEL[u.role] ?? u.role}</b>
                <span>{u.fullName} — {u.phone}{u.organization ? ` (${u.organization})` : ''}</span>
                <small>{u.status}</small>
                <button className="light" type="button" style={{ padding: '4px 10px', fontSize: 12 }} disabled={loading === `reset-${u.id}`} onClick={() => void resetUserPassword(u)}>{loading === `reset-${u.id}` ? '…' : 'የይለፍ ቃል አድስ'}</button>
              </li>
            ))}
          </ol>
        ) : <p className="empty">ምንም ተጠቃሚ አልተገኘም።</p>}
      </section>
    </AppShell>
  );
}
