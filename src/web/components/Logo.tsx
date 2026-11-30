/** Our own mark: a chat bubble holding an hourglass — a time capsule of chats. Not related to Meta's marks. */
export function Logo({ size = 40 }: { size?: number }) {
  return (
    <svg viewBox="0 0 128 128" width={size} height={size} aria-hidden="true">
      <defs>
        <linearGradient id="fae-bg" x1="12" y1="10" x2="116" y2="118" gradientUnits="userSpaceOnUse">
          <stop offset="0" stopColor="#3B8BFF" />
          <stop offset="1" stopColor="#0B3D91" />
        </linearGradient>
      </defs>
      <rect x="8" y="10" width="112" height="90" rx="28" fill="url(#fae-bg)" />
      <path d="M106 84C104 102 108 112 116 121 100 117 84 108 70 96Z" fill="url(#fae-bg)" />
      <path d="M45 28h38M45 82h38" stroke="#fff" strokeWidth="8" strokeLinecap="round" />
      <path d="M50 32c0 12 9 17 14 23-5 6-14 11-14 23h28c0-12-9-17-14-23 5-6 14-11 14-23Z" fill="none" stroke="#fff" strokeWidth="6" strokeLinejoin="round" />
      <path d="M56 41h16c-2 5-5 7-8 11-3-4-6-6-8-11ZM53 76c1-7 6-9 11-14 5 5 10 7 11 14Z" fill="#FFC145" />
    </svg>
  );
}
