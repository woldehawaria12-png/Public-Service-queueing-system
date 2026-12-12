'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

type HistoryItem = { toStatus: string; createdAt: string; note: string | null; changedBy?: { fullName: string } | null };
type Investigation = { id: string; title: string; status: string; findings?: string | null; recommendations?: string | null; conclusion?: string | null };
type DriverResponse = { id: string; explanation: string; createdAt: string; driver?: { fullName: string } };
type Attachment = { id: string; fileUrl: string; fileName: string; fileType: string; createdAt: string };
type Complaint = {
  id: string; complaintNumber: string; subject: string; description: string; status: string;
  severity: string; priority: string; createdAt: string; location?: string | null; route?: string | null;
  incidentDate?: string | null; incidentTime?: string | null; resolution?: string | null; driverId?: string | null;
  passenger: { fullName: string; phone: string; organization: string };
  bus?: { sideNumber: string; name: string; route: string } | null;
  driver?: { fullName: string; phone: string } | null;
  category: { name: string };
  assignedTo?: { fullName: string; role: string } | null;
  investigations: Investigation[];
  driverResponses: DriverResponse[];
  attachments: Attachment[];
  feedback?: { rating: number; comment?: string | null } | null;
  statusHistory: HistoryItem[];
};
type StaffUser = { id: string; fullName: string; role: string };
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const API_ORIGIN = API.replace(/\/api\/?$/, '');
const AUTH_KEY = 'busqueue_auth';
const STAFF_ROLES = ['SUPERVISOR', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER', 'ORG_HEAD', 'ADMIN', 'DRIVER'];

const STATUS_LABEL: Record<string, string> = {
  SUBMITTED: 'ቀርቧል', UNDER_REVIEW: 'በግምገማ ላይ', ACCEPTED: 'ተቀብሏል', REJECTED: 'ውድቅ ተደርጓል',
  ASSIGNED: 'ተመድቧል', UNDER_INVESTIGATION: 'በምርመራ ላይ', AWAITING_DRIVER_RESPONSE: 'የሾፌር መልስ በመጠባበቅ ላይ',
  AWAITING_PASSENGER_INFORMATION: 'ተጨማሪ መረጃ በመጠባበቅ ላይ', INVESTIGATION_COMPLETED: 'ምርመራ ተጠናቋል',
  RETURNED_FOR_REVISION: 'ለማስተካከያ ተመልሷል', ESCALATED: 'ከፍ ብሏል', RESOLVED: 'ተፈትሯል',
  CLOSED: 'ተዘግቷል', REOPENED: 'እንደገና ተከፍቷል'
};
const STATUS_OPTIONS: Record<string, string[]> = {
  ADMIN: ['UNDER_REVIEW', 'ACCEPTED', 'REJECTED', 'ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION', 'AWAITING_PASSENGER_INFORMATION'],
  COMPLAINTS_MANAGER: ['UNDER_REVIEW', 'ACCEPTED', 'REJECTED', 'ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION', 'AWAITING_PASSENGER_INFORMATION'],
  ORG_HEAD: ['ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION'],
  SUPERVISOR: ['UNDER_INVESTIGATION', 'INVESTIGATION_COMPLETED', 'AWAITING_DRIVER_RESPONSE'],
  COMPLAINTS_OFFICER: ['UNDER_INVESTIGATION', 'INVESTIGATION_COMPLETED', 'AWAITING_DRIVER_RESPONSE', 'RETURNED_FOR_REVISION']
};
const ROLE_LABEL: Record<string, string> = {
  SUPERVISOR: 'ተቆጣጣሪ', COMPLAINTS_OFFICER: 'የቅሬታ ኦፊሰር', COMPLAINTS_MANAGER: 'የቅሬታ ሥራ አስኪያጅ',
  ORG_HEAD: 'የተቋም ሀላፊ', ADMIN: 'አስተዳዳሪ', DRIVER: 'ሾፌር', PASSENGER: 'ተሳፋሪ'
};

function fmtDate(iso: string) {
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

export default function ComplaintCasesPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [complaints, setComplaints] = useState<Complaint[]>([]);
  const [selected, setSelected] = useState<Complaint | null>(null);
  const [staffUsers, setStaffUsers] = useState<StaffUser[]>([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);

  const [statusForm, setStatusForm] = useState({ status: '', note: '', resolution: '' });
  const [assignForm, setAssignForm] = useState({ assigneeId: '', reason: '' });
  const [driverForm, setDriverForm] = useState({ explanation: '' });
  const [invForm, setInvForm] = useState({ title: '', findings: '', conclusion: '', recommendations: '', submit: false });
  const [exportFrom, setExportFrom] = useState('');
  const [exportTo, setExportTo] = useState('');

  const router = useRouter();
  const role = session?.user.role ?? '';
  const canManage = ['ADMIN', 'COMPLAINTS_MANAGER', 'ORG_HEAD'].includes(role);
  const canInvestigate = ['SUPERVISOR', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER', 'ADMIN'].includes(role);
  const isDriver = role === 'DRIVER';

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (!STAFF_ROLES.includes(data.user.role)) { router.replace('/'); return; }
      setSession(data);
      load(data.token);
      if (['ADMIN', 'COMPLAINTS_MANAGER'].includes(data.user.role)) loadStaff(data.token);
    } catch { router.replace('/login'); }
  }, [router]);

  async function load(token: string) {
    try {
      const res = await fetch(`${API}/complaints${statusFilter ? `?status=${statusFilter}` : ''}`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) setComplaints(await res.json());
      else setError('ዝርዝር መጫን አልተቻለም።');
    } catch { setError('የኔትወርክ ስህተት።'); }
  }

  async function loadStaff(token: string) {
    try {
      const res = await fetch(`${API}/admin/users`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) {
        const users = await res.json();
        setStaffUsers(users.filter((u: StaffUser) => ['SUPERVISOR', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER'].includes(u.role)));
      }
    } catch { /* ignore */ }
  }

  async function openDetail(c: Complaint) {
    setSelected(c);
    setStatusForm({ status: '', note: '', resolution: '' });
    setDriverForm({ explanation: '' });
    const inv = c.investigations[0];
    setInvForm(inv ? { title: inv.title, findings: inv.findings ?? '', conclusion: inv.conclusion ?? '', recommendations: inv.recommendations ?? '', submit: false } : { title: '', findings: '', conclusion: '', recommendations: '', submit: false });
  }

  async function callApi(path: string, method: string, body?: unknown) {
    setBusy(true); setError(''); setMessage('');
    try {
      const res = await fetch(`${API}/complaints/${selected!.id}${path}`, {
        method,
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${session!.token}` },
        body: body ? JSON.stringify(body) : undefined
      });
      const data = await res.json();
      if (!res.ok) throw new Error(Array.isArray(data.message) ? data.message[0] : data.message || 'ተግባራዊ ስህተት');
      setMessage('በተሳካ ሁኔታ ተጠናቋል።');
      await load(session!.token);
      const refreshed = complaints.find(x => x.id === selected!.id);
      if (refreshed) setSelected(refreshed);
      else {
        const res2 = await fetch(`${API}/complaints/${selected!.id}`, { headers: { Authorization: `Bearer ${session!.token}` } });
        if (res2.ok) setSelected(await res2.json());
      }
      return data;
    } catch (err) {
      setError(err instanceof Error ? err.message : 'ተግባራዊ ስህተት');
      return null;
    } finally { setBusy(false); }
  }

  async function uploadAttachment(file: File) {
    if (!selected || !session) return;
    setBusy(true); setError(''); setMessage('');
    try {
      const fd = new FormData();
      fd.append('file', file);
      const res = await fetch(`${API}/complaints/${selected.id}/attachments`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${session.token}` },
        body: fd
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.message || 'ፋይል መስቀል አልተቻለም።');
      setMessage('ፋይል ተስቷል።');
      const res2 = await fetch(`${API}/complaints/${selected.id}`, { headers: { Authorization: `Bearer ${session.token}` } });
      if (res2.ok) setSelected(await res2.json());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'ፋይል መስቀል አልተቻለም።');
    } finally { setBusy(false); }
  }

  async function downloadExport(format: 'csv' | 'pdf') {
    if (!session) return;
    const params = new URLSearchParams({ format });
    if (exportFrom) params.set('from', exportFrom);
    if (exportTo) params.set('to', exportTo);
    const res = await fetch(`${API}/complaints/reports/export?${params}`, { headers: { Authorization: `Bearer ${session.token}` } });
    if (!res.ok) { setError('ሪፖርት ማውረድ አልተቻለም።'); return; }
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `complaints-report.${format}`;
    a.click();
    URL.revokeObjectURL(url);
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.replace('/login');
  }

  if (!session) return null;

  const statusOptions = STATUS_OPTIONS[role] ?? [];

  return (
    <AppShell user={session.user} onLogout={logout}>
      <div className="section-heading">
        <div>
          <h1 style={{ margin: 0 }}>የቅሬታ ጉዳዮች</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>አቤቱታዎችን ይመልከቱ፣ ያመድቡ እና ይመርምሩ</p>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          <input type="date" value={exportFrom} onChange={e => setExportFrom(e.target.value)} style={{ maxWidth: 150 }} title="ከ" />
          <input type="date" value={exportTo} onChange={e => setExportTo(e.target.value)} style={{ maxWidth: 150 }} title="እስከ" />
          <button type="button" className="light" onClick={() => downloadExport('csv')}>CSV አውርድ</button>
          <button type="button" className="light" onClick={() => downloadExport('pdf')}>PDF አውርድ</button>
          <select value={statusFilter} onChange={e => { setStatusFilter(e.target.value); }} style={{ maxWidth: 200 }}>
            <option value="">ሁሉም ሁኔታዎች</option>
            {Object.entries(STATUS_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </div>
      </div>

      {error && <p className="auth-error">{error}</p>}
      {message && <p className="notice">{message}</p>}

      <div className="grid" style={{ gridTemplateColumns: selected ? 'minmax(300px,1fr) minmax(380px,1.2fr)' : '1fr' }}>
        <div className="panel">
          <h2>ዝርዝር ({complaints.length})</h2>
          {complaints.length === 0 ? <p className="empty">አቤቱታዎች የሉም።</p> : (
            <table className="history-table">
              <thead><tr><th>ቁጥር</th><th>ርዕስ</th><th>ተሳፋሪ</th><th>ሁኔታ</th></tr></thead>
              <tbody>
                {complaints.map(c => (
                  <tr key={c.id} onClick={() => openDetail(c)} style={{ cursor: 'pointer', background: selected?.id === c.id ? '#f0f6ff' : undefined }}>
                    <td><b>{c.complaintNumber}</b></td>
                    <td>{c.subject}</td>
                    <td>{c.passenger.fullName}</td>
                    <td><span className="queue-card-status status-waiting">{STATUS_LABEL[c.status] ?? c.status}</span></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>

        {selected && (
          <div className="panel">
            <div className="section-heading">
              <h2 style={{ margin: 0 }}>{selected.complaintNumber}</h2>
              <button type="button" className="light" onClick={() => setSelected(null)}>✕</button>
            </div>
            <p><b>{selected.subject}</b></p>
            <p className="muted">
              {selected.category.name} · {STATUS_LABEL[selected.status] ?? selected.status} · {fmtDate(selected.createdAt)}
              {selected.assignedTo && ` · ተመድቧልለት: ${selected.assignedTo.fullName}`}
            </p>
            <p style={{ whiteSpace: 'pre-wrap' }}>{selected.description}</p>
            <table className="history-table">
              <tbody>
                <tr><td className="muted">ተሳፋሪ</td><td>{selected.passenger.fullName} · {selected.passenger.phone}</td></tr>
                {selected.bus && <tr><td className="muted">አውቶቡስ</td><td>{selected.bus.sideNumber} · {selected.bus.name} · {selected.bus.route}</td></tr>}
                {selected.driver && <tr><td className="muted">ሾፌር</td><td>{selected.driver.fullName} · {selected.driver.phone}</td></tr>}
                {selected.location && <tr><td className="muted">ቦታ</td><td>{selected.location}</td></tr>}
                {selected.route && <tr><td className="muted">መንገድ</td><td>{selected.route}</td></tr>}
                {selected.incidentDate && <tr><td className="muted">የክስተቱ ቀን/ሰዓት</td><td>{selected.incidentDate}{selected.incidentTime ? ` ${selected.incidentTime}` : ''}</td></tr>}
              </tbody>
            </table>

            {selected.driverResponses.length > 0 && (
              <div style={{ marginTop: 14 }}>
                <h3>የሾፌር መልሶች</h3>
                {selected.driverResponses.map(r => (
                  <div key={r.id} style={{ background: '#f8faff', border: '1px solid var(--line)', borderRadius: 10, padding: 10, marginBottom: 8 }}>
                    <div className="muted" style={{ fontSize: 12 }}>{r.driver?.fullName ?? 'ሾፌር'} · {fmtDate(r.createdAt)}</div>
                    <div>{r.explanation}</div>
                  </div>
                ))}
              </div>
            )}

            {selected.investigations.length > 0 && (
              <div style={{ marginTop: 14 }}>
                <h3>ምርመራ: {selected.investigations[0].title} ({selected.investigations[0].status})</h3>
                {selected.investigations[0].findings && <p><b>ግኝቶች:</b> {selected.investigations[0].findings}</p>}
                {selected.investigations[0].conclusion && <p><b>መደምደሚያ:</b> {selected.investigations[0].conclusion}</p>}
                {selected.investigations[0].recommendations && <p><b>ምክሮች:</b> {selected.investigations[0].recommendations}</p>}
              </div>
            )}

            {(selected.attachments ?? []).length > 0 && (
              <div style={{ marginTop: 14 }}>
                <h3>የደረሰ ፋይሎች ({(selected.attachments ?? []).length})</h3>
                <ul className="queue-list">
                  {(selected.attachments ?? []).map(a => (
                    <li key={a.id} style={{ gridTemplateColumns: '1fr auto' }}>
                      <div>📎 {a.fileName} <span className="muted" style={{ fontSize: 12 }}>({a.fileType})</span></div>
                      <a href={a.fileUrl.startsWith('http') ? a.fileUrl : `${API_ORIGIN}${a.fileUrl}`} target="_blank" rel="noreferrer" className="admin-card-link">ክፈት</a>
                    </li>
                  ))}
                </ul>
              </div>
            )}

            <div style={{ marginTop: 14 }}>
              <h3>ፋይል አያይዝ</h3>
              <input type="file" accept="image/*,.pdf" disabled={busy} onChange={e => { const f = e.target.files?.[0]; if (f) void uploadAttachment(f); e.target.value = ''; }} />
              <p className="muted" style={{ fontSize: 12, margin: '4px 0 0' }}>ምስሎች ወይም PDF፣ ከፍተኛው 10MB</p>
            </div>

            {selected.feedback && (
              <div style={{ marginTop: 14, background: '#fffbeb', border: '1px solid #fde68a', borderRadius: 10, padding: 10 }}>
                <b>የተሳፋሪ ግምገማ:</b> {'⭐'.repeat(selected.feedback.rating)} {selected.feedback.comment}
              </div>
            )}

            <h3 style={{ marginTop: 16 }}>የሁኔታ ታሪክ</h3>
            <ul className="queue-list">
              {selected.statusHistory.map((h, i) => (
                <li key={i} style={{ gridTemplateColumns: '1fr auto' }}>
                  <div>
                    <b>{STATUS_LABEL[h.toStatus] ?? h.toStatus}</b>
                    {h.changedBy && <span className="muted" style={{ fontSize: 12 }}> · {h.changedBy.fullName}</span>}
                    {h.note && <div className="muted" style={{ fontSize: 12 }}>{h.note}</div>}
                  </div>
                  <small>{fmtDate(h.createdAt)}</small>
                </li>
              ))}
            </ul>

            {isDriver && selected.driverId === session.user.id && !['CLOSED', 'RESOLVED'].includes(selected.status) && (
              <div style={{ marginTop: 16, borderTop: '1px solid var(--line)', paddingTop: 14 }}>
                <h3>መልስዎን ያስገቡ</h3>
                <label>መብራሪያ<textarea rows={4} value={driverForm.explanation} onChange={e => setDriverForm({ explanation: e.target.value })} placeholder="ስለ ቅሬታው መልስዎን ይጻፉ…" style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>
                <button type="button" disabled={busy || driverForm.explanation.length < 5} onClick={() => callApi('/driver-response', 'POST', { explanation: driverForm.explanation })}>መልስ አስገባ</button>
              </div>
            )}

            {canInvestigate && !isDriver && (
              <div style={{ marginTop: 16, borderTop: '1px solid var(--line)', paddingTop: 14 }}>
                <h3>ምርመራ ሪፖርት</h3>
                <label>ርዕስ<input value={invForm.title} onChange={e => setInvForm({ ...invForm, title: e.target.value })} placeholder="ምርመራ ርዕስ" /></label>
                <label>ግኝቶች<textarea rows={3} value={invForm.findings} onChange={e => setInvForm({ ...invForm, findings: e.target.value })} style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>
                <label>መደምደሚያ<textarea rows={2} value={invForm.conclusion} onChange={e => setInvForm({ ...invForm, conclusion: e.target.value })} style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>
                <label>ምክሮች<textarea rows={2} value={invForm.recommendations} onChange={e => setInvForm({ ...invForm, recommendations: e.target.value })} style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  <button type="button" disabled={busy || invForm.title.length < 3} onClick={() => callApi('/investigation', 'POST', { ...invForm, submit: false })}>ረቂብ አስቀምጥ</button>
                  <button type="button" className="light" disabled={busy || !invForm.findings || !invForm.recommendations} onClick={() => callApi('/investigation', 'POST', { ...invForm, submit: true })}>አስገባ እና አጠናቅቅ</button>
                </div>
              </div>
            )}

            {(canManage || statusOptions.length > 0) && !isDriver && (
              <div style={{ marginTop: 16, borderTop: '1px solid var(--line)', paddingTop: 14 }}>
                <h3>ሁኔታ ዝርዝር</h3>
                <div className="grid" style={{ gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                  <label>አዲስ ሁኔታ
                    <select value={statusForm.status} onChange={e => setStatusForm({ ...statusForm, status: e.target.value })}>
                      <option value="">ይምረጡ…</option>
                      {statusOptions.map(s => <option key={s} value={s}>{STATUS_LABEL[s] ?? s}</option>)}
                    </select>
                  </label>
                  <label>ማስታወሻ<input value={statusForm.note} onChange={e => setStatusForm({ ...statusForm, note: e.target.value })} placeholder={statusForm.status === 'REJECTED' || statusForm.status === 'RETURNED_FOR_REVISION' ? 'ያስፈልጋል' : 'አማራጭ'} /></label>
                </div>
                {(statusForm.status === 'RESOLVED' || statusForm.status === 'CLOSED') && (
                  <label>መፍትሄ<textarea rows={3} value={statusForm.resolution} onChange={e => setStatusForm({ ...statusForm, resolution: e.target.value })} style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>
                )}
                <button type="button" disabled={busy || !statusForm.status} onClick={() => callApi('/status', 'PATCH', { status: statusForm.status, note: statusForm.note || undefined, resolution: statusForm.resolution || undefined })}>ሁኔታ አዘምን</button>
              </div>
            )}

            {canManage && (
              <div style={{ marginTop: 16, borderTop: '1px solid var(--line)', paddingTop: 14 }}>
                <h3>ምደባ</h3>
                <div className="grid" style={{ gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                  <label>ለማመደብ ሰው
                    <select value={assignForm.assigneeId} onChange={e => setAssignForm({ ...assignForm, assigneeId: e.target.value })}>
                      <option value="">ይምረጡ…</option>
                      {staffUsers.map(u => <option key={u.id} value={u.id}>{u.fullName} ({ROLE_LABEL[u.role] ?? u.role})</option>)}
                    </select>
                  </label>
                  <label>ምክንያት<input value={assignForm.reason} onChange={e => setAssignForm({ ...assignForm, reason: e.target.value })} /></label>
                </div>
                <button type="button" disabled={busy || !assignForm.assigneeId} onClick={() => callApi('/assign', 'POST', assignForm)}>አምድብ</button>
              </div>
            )}
          </div>
        )}
      </div>
    </AppShell>
  );
}
