'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
type Bus = { id: string; name: string; sideNumber: string; route: string };
type Stats = { total: number; waiting: number; boarding: number; boarded: number; cancelled: number };
type DayRow = Stats & { date: string };
type BusRow = Stats & { busId: string; name: string; sideNumber: string };
type Report = { period: string; from: string; to: string; totals: Stats; byDay: DayRow[]; byBus: BusRow[] };

const PERIODS = [
  { key: 'daily', label: 'ዕለታዊ' },
  { key: 'weekly', label: 'ሳምንታዊ' },
  { key: 'monthly', label: 'ወርሃዊ' },
  { key: 'yearly', label: 'ዓመታዊ' }
] as const;

export default function SupervisorReportsPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);
  const [buses, setBuses] = useState<Bus[]>([]);
  const [busId, setBusId] = useState('');
  const [period, setPeriod] = useState<'daily' | 'weekly' | 'monthly' | 'yearly'>('daily');
  const [report, setReport] = useState<Report | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  const loadReport = useCallback(async (token: string, p: string, bId: string) => {
    setLoading(true); setError('');
    try {
      const params = new URLSearchParams({ period: p });
      if (bId) params.set('busId', bId);
      const res = await fetch(`${API}/supervisor/reports?${params}`, { headers: { Authorization: `Bearer ${token}` } });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Report failed.');
      setReport(result);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unexpected error.');
      setReport(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'SUPERVISOR' && data.user.role !== 'ADMIN') { router.replace('/'); return; }
      setSession(data);
      fetch(`${API}/buses`, { headers: { Authorization: `Bearer ${data.token}` } })
        .then(r => (r.ok ? r.json() : []))
        .then((list: Bus[]) => setBuses(list))
        .catch(() => {});
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router]);

  useEffect(() => {
    if (session) void loadReport(session.token, period, busId);
  }, [session, period, busId, loadReport]);

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.push('/login');
  }

  if (!checked || !session) return null;

  const statCards: { label: string; value: number }[] = report ? [
    { label: 'ጠቅላላ ወረፋዎች', value: report.totals.total },
    { label: 'በመጠባበቅ ላይ', value: report.totals.waiting },
    { label: 'በመሳፈር ላይ', value: report.totals.boarding },
    { label: 'ተሳፍረዋል', value: report.totals.boarded },
    { label: 'ተሰርዘዋል', value: report.totals.cancelled }
  ] : [];

  return (
    <main className="shell">
      <header>
        <div className="brand"><img src="/pb.jpg" alt="ወረፋ ሎጎ" className="brand-logo" /> <span>ተቆጣጣሪ — ሪፖርቶች</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/supervisor">የወረፋ አስተዳደር</Link>
          <Link href="/">የወረፋ ገጽ</Link>
          <button className="link-btn" type="button" onClick={logout}>ውጣ</button>
        </div>
      </header>

      <section className="panel">
        <div className="section-heading">
          <div><h2>የወረፋ ሪፖርት</h2><p className="muted">{report ? `${report.from} → ${report.to}` : 'ጊዜ ይምረጡ'}</p></div>
          <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
            <select value={busId} onChange={e => setBusId(e.target.value)}>
              <option value="">ሁሉም አውቶቡሶች</option>
              {buses.map(b => <option key={b.id} value={b.id}>{b.sideNumber} — {b.name}</option>)}
            </select>
            <div style={{ display: 'flex', gap: 4 }}>
              {PERIODS.map(p => (
                <button key={p.key} type="button" className={period === p.key ? '' : 'light'} onClick={() => setPeriod(p.key)}>{p.label}</button>
              ))}
            </div>
          </div>
        </div>

        {loading && <p className="muted">ሪፖርት በመጫን ላይ…</p>}
        {error && <p className="auth-error" role="alert">{error}</p>}

        {report && !loading && (
          <>
            <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', margin: '10px 0 18px' }}>
              {statCards.map(s => (
                <div key={s.label} className="panel" style={{ flex: '1 1 120px', padding: 14, textAlign: 'center' }}>
                  <div style={{ fontSize: 24, fontWeight: 800, color: 'var(--blue)' }}>{s.value}</div>
                  <div className="muted" style={{ margin: 0 }}>{s.label}</div>
                </div>
              ))}
            </div>

            <h3 style={{ margin: '18px 0 8px' }}>{period === 'yearly' ? 'በወር' : 'በቀን'}</h3>
            {report.byDay.length ? (
              <ol className="queue-list">
                {report.byDay.map(d => (
                  <li key={d.date}>
                    <b>{d.date}</b>
                    <span>{d.total} ወረፋዎች — {d.boarded} ተሳፍረዋል, {d.waiting} በመጠባበቅ ላይ, {d.boarding} በመሳፈር ላይ, {d.cancelled} ተሰርዘዋል</span>
                    <small>{d.total ? Math.round((d.boarded / d.total) * 100) : 0}% ተሳፍረዋል</small>
                  </li>
                ))}
              </ol>
            ) : <p className="empty">በዚህ ጊዜ ውስጥ የወረፋ መረጃ የለም።</p>}

            <h3 style={{ margin: '18px 0 8px' }}>በአውቶቡስ</h3>
            {report.byBus.length ? (
              <ol className="queue-list">
                {report.byBus.map(b => (
                  <li key={b.busId}>
                    <b>{b.sideNumber}</b>
                    <span>{b.name}</span>
                    <small>{b.total} ወረፋዎች · {b.boarded} ተሳፍረዋል · {b.cancelled} ተሰርዘዋል</small>
                  </li>
                ))}
              </ol>
            ) : <p className="empty">የአውቶቡስ መረጃ የለም።</p>}
          </>
        )}
      </section>
    </main>
  );
}
