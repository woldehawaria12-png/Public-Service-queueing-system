import type { MetadataRoute } from 'next';

export default function manifest(): MetadataRoute.Manifest {
  return {
    name: 'የአውቶቡስ ወረፋ እና ቲኬት',
    short_name: 'ወረፋ',
    description: 'የተሳፋሪ ምዝገባ፣ የአውቶቡስ ወረፋዎች እና የቲኬት አስተዳደር',
    start_url: '/',
    display: 'standalone',
    background_color: '#f3f6fb',
    theme_color: '#14213d',
    orientation: 'portrait',
    icons: [
      { src: '/icons/icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
      { src: '/icons/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
      { src: '/icons/icon-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' }
    ]
  };
}
