'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useRef, useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';

type AuthResponse = {
  user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null };
  token: string;
};

export default function RegisterPage() {
  const router = useRouter();
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [organization, setOrganization] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [photo, setPhoto] = useState<File | null>(null);
  const [photoPreview, setPhotoPreview] = useState<string>('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  function pickPhoto(file: File | null) {
    setPhoto(file);
    setPhotoPreview(file ? URL.createObjectURL(file) : '');
  }

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setMessage(''); setError('');
    if (password !== confirm) { setError('የይለፍ ቃሎች አይዛመዱም።'); return; }
    if (photo && photo.size > 2 * 1024 * 1024) { setError('ፎቶው ከ 2 ሜባ መብለጥ የለበትም።'); return; }
    setLoading(true);
    try {
      const form = new FormData();
      form.append('fullName', fullName);
      form.append('phone', phone);
      form.append('password', password);
      if (organization) form.append('organization', organization);
      if (photo) form.append('photo', photo);

      const response = await fetch(`${API}/auth/register`, { method: 'POST', body: form });
      const result = await response.json();
      if (!response.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Registration failed.');
      const data = result as AuthResponse;
      localStorage.setItem('busqueue_auth', JSON.stringify(data));
      setMessage('መለያ ተፈጥሯል። በመሄድ ላይ…');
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
        <h1>መለያ ፍጠር</h1>
        <p className="muted">እንደ ተሳፋሪ ይመዝገቡ ለአውቶቡስ ወረፋዎች ለመቀላቀል።</p>
        <form onSubmit={handleSubmit}>
          <div className="photo-picker">
            {photoPreview ? <img src={photoPreview} alt="Preview" className="photo-preview" /> : <div className="photo-preview photo-placeholder">📷</div>}
            <div>
              <label className="photo-label">የመገለጫ ፎቶ <small className="field-hint">(አማራጭ፣ ከፍተኛው 2 ሜባ)</small></label>
              <input ref={fileInputRef} type="file" accept="image/jpeg,image/png,image/webp,image/gif" style={{ display: 'none' }} onChange={e => pickPhoto(e.target.files?.[0] ?? null)} />
              <button type="button" className="light" onClick={() => fileInputRef.current?.click()}>{photo ? 'ፎቶ ይቀይሩ' : 'ፎቶ ይምረጡ'}</button>
              {photo && <button type="button" className="link-btn" onClick={() => pickPhoto(null)}>አስወግድ</button>}
            </div>
          </div>
          <label>ሙሉ ስም
            <input required value={fullName} onChange={e => setFullName(e.target.value)} placeholder="ሙሉ ስምዎ" autoComplete="name" />
          </label>
          <label>ስልክ ቁጥር
            <input required type="tel" value={phone} onChange={e => setPhone(e.target.value)} placeholder="ለምሳሌ 0912345678" autoComplete="tel" />
          </label>
          <label>ድርጅት <small className="field-hint">(አማራጭ)</small>
            <input value={organization} onChange={e => setOrganization(e.target.value)} placeholder="ኩባንያ ወይም ድርጅት" autoComplete="organization" />
          </label>
          <label>የይለፍ ቃል
            <input required type="password" minLength={8} value={password} onChange={e => setPassword(e.target.value)} placeholder="ቢያንስ 8 ቁምፊዎች" autoComplete="new-password" />
          </label>
          <label>የይለፍ ቃል አረጋግጥ
            <input required type="password" minLength={8} value={confirm} onChange={e => setConfirm(e.target.value)} placeholder="የይለፍ ቃልዎን ደግም" autoComplete="new-password" />
          </label>
          <button disabled={loading}>{loading ? 'መለያ በመፍጠር ላይ…' : 'መለያ ፍጠር'}</button>
          {error && <p className="auth-error" role="alert">{error}</p>}
          {message && <p className="notice" role="status">{message}</p>}
        </form>
        <p className="auth-switch">መለያ አለዎት? <Link href="/login">ግባ</Link></p>
      </div>
    </main>
  );
}
