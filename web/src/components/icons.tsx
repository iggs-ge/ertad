import type { ReactNode } from 'react'

// One drawing style: 24 px grid, 1.8 px rounded lines, no fills.
const paths = {
  // member navigation. A group is a house with several windows.
  home: <path d="M4 11.2 12 4l8 7.2V19a1 1 0 0 1-1 1h-4.5v-5.5h-5V20H5a1 1 0 0 1-1-1z" />,
  groups: <path d="M5 20.5V4.5a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v16M3.5 20.5h17M9 7.5h1M14 7.5h1M9 11.5h1M14 11.5h1M9 15.5h1M14 15.5h1" />,
  want: <path d="M12 5v14M5 12h14" />,
  list: <path d="M9.5 6H20M9.5 12H20M9.5 18H20M4 6l1.2 1.2L7.4 5M4 12l1.2 1.2L7.4 11M4 18l1.2 1.2L7.4 17" />,
  orders: <path d="M5.5 8.5h13l1 10.7a1 1 0 0 1-1 1.1h-13a1 1 0 0 1-1-1.1zM8.5 11V7.5a3.5 3.5 0 0 1 7 0V11" />,
  savings: (
    <>
      <path d="M4 7c0-1.7 2.5-3 5.5-3S15 5.3 15 7s-2.5 3-5.5 3S4 8.7 4 7ZM4 7v4.5c0 1.5 2 2.7 4.5 3M4 11.5V16c0 1.5 2 2.7 4.5 3M15 7v2.2" />
      <circle cx="15.8" cy="15.5" r="4.7" />
    </>
  ),
  household: (
    <>
      <circle cx="9" cy="8" r="3.2" />
      <path d="M3.5 19.5c0-3.3 2.4-5.5 5.5-5.5s5.5 2.2 5.5 5.5M15.5 5.2a3.2 3.2 0 0 1 0 5.6M17 14.4c2.1.7 3.5 2.6 3.5 5.1" />
    </>
  ),
  // operator navigation
  today: <path d="M4 13.5 6.2 5.3a1 1 0 0 1 1-.8h9.6a1 1 0 0 1 1 .8L20 13.5V19a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1zM4 13.5h4.5l1.2 2.5h4.6l1.2-2.5H20" />,
  demand: <path d="M5 20v-6M10 20V9M15 20v-8M20 20V4.5M3 20h19" />,
  deliveries: (
    <>
      <path d="M8.5 17H14V6.5a1 1 0 0 0-1-1H4a1 1 0 0 0-1 1V16a1 1 0 0 0 1 1h.7M14 9.5h3.6a1 1 0 0 1 .8.4l2.4 3.2a1 1 0 0 1 .2.6V16a1 1 0 0 1-1 1h-.6M14 17h1.5" />
      <circle cx="6.6" cy="17.5" r="1.9" />
      <circle cx="17.4" cy="17.5" r="1.9" />
    </>
  ),
  suppliers: <path d="M4.5 10.5V19a1 1 0 0 0 1 1h13a1 1 0 0 0 1-1v-8.5M3.5 8 5.5 4h13l2 4a2.8 2.8 0 0 1-5.6 0 2.9 2.9 0 0 1-5.8 0 2.8 2.8 0 0 1-5.6 0ZM9.5 20v-5h5v5" />,
  catalogue: <path d="M4.5 4.5H10V10H4.5zM14 4.5h5.5V10H14zM4.5 14H10v5.5H4.5zM14 14h5.5v5.5H14z" />,
  messages: <path d="M4 6h16a.5.5 0 0 1 .5.5v11a1 1 0 0 1-1 1h-15a1 1 0 0 1-1-1v-11A.5.5 0 0 1 4 6ZM3.8 6.5 12 13l8.2-6.5" />,
  money: (
    <>
      <path d="M3.5 6.5h17v11h-17z" />
      <circle cx="12" cy="12" r="2.4" />
      <path d="M6.5 9.5v0M17.5 14.5v0" />
    </>
  ),
  numbers: <path d="M4 4v15a1 1 0 0 0 1 1h15.5M7.5 15l4-4.5 3 2.5 5-6.5" />,
  problems: <path d="M12 8.5v4.5M12 16.4v.1M10.3 4.5 3.2 17a2 2 0 0 0 1.7 3h14.2a2 2 0 0 0 1.7-3L13.7 4.5a2 2 0 0 0-3.4 0Z" />,
  areas: (
    <>
      <path d="M12 21c4.3-4.2 6.5-7.7 6.5-10.7a6.5 6.5 0 1 0-13 0C5.5 13.3 7.7 16.8 12 21Z" />
      <circle cx="12" cy="10.2" r="2.3" />
    </>
  ),
  settings: (
    <>
      <path d="M4 7h9M17.5 7H20M4 17h2.5M11 17h9" />
      <circle cx="15.2" cy="7" r="2.2" />
      <circle cx="8.7" cy="17" r="2.2" />
    </>
  ),
  // actions
  menu: <path d="M4 7h16M4 12h16M4 17h16" />,
  more: <path d="M5.5 12v0M12 12v0M18.5 12v0" strokeWidth="2.8" />,
  close: <path d="m6 6 12 12M18 6 6 18" />,
  search: (
    <>
      <circle cx="11" cy="11" r="6.5" />
      <path d="m16 16 4.5 4.5" />
    </>
  ),
  back: <path d="m14.5 5.5-6.5 6.5 6.5 6.5" />,
  next: <path d="m9.5 5.5 6.5 6.5-6.5 6.5" />,
  down: <path d="m5.5 9 6.5 6.5L18.5 9" />,
  external: <path d="M10 5H6a1 1 0 0 0-1 1v12a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-4M13.5 4.5h6v6M19 5l-8 8" />,
  share: <path d="M12 14.5V4M8 7.5 12 3.7l4 3.8M7 11H5.5v8.5a1 1 0 0 0 1 1h11a1 1 0 0 0 1-1V11H17" />,
  copy: <path d="M9 8.5h9.5a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1v-10a1 1 0 0 1 1-1ZM16 5.5v-1a1 1 0 0 0-1-1H5.5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1H8" />,
  edit: <path d="m5 19 1-4L16.3 4.7a1.5 1.5 0 0 1 2.1 0l.9.9a1.5 1.5 0 0 1 0 2.1L9 18z" />,
  remove: <path d="M4.5 7h15M9.5 7V4.5h5V7M6.5 7l.8 12a1 1 0 0 0 1 1h7.4a1 1 0 0 0 1-1l.8-12M10.2 11v5M13.8 11v5" />,
  print: <path d="M7.5 8.5v-5h9v5M7.5 16.5h-3a1 1 0 0 1-1-1v-6a1 1 0 0 1 1-1h15a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1h-3M7.5 13.5h9v7h-9z" />,
  signOut: <path d="M14 4.5H6a1 1 0 0 0-1 1v13a1 1 0 0 0 1 1h8M10.5 12h9.5M16.5 8.5 20 12l-3.5 3.5" />,
  minus: <path d="M6 12h12" />,
  plus: <path d="M12 6v12M6 12h12" />,
  // things and states
  bell: <path d="M6.5 16.5V11a5.5 5.5 0 0 1 11 0v5.5l1.5 1.5H5zM10.3 20.5h3.4" />,
  check: <path d="m5 12.8 4.5 4.5L19.5 7" />,
  warning: <path d="M12 7.5v6M12 16.9v.1M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />,
  info: <path d="M12 11v5.5M12 7.6v.1M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />,
  clock: <path d="M12 7v5.3l3.3 2M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />,
  calendar: <path d="M5 5.5h14a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6.5a1 1 0 0 1 1-1ZM4 10h16M8.5 3.5v4M15.5 3.5v4" />,
  repeat: <path d="M5 11.5A7 7 0 0 1 17.2 7L19 9M19 4.5V9h-4.5M19 12.5A7 7 0 0 1 6.8 17L5 15M5 19.5V15h4.5" />,
  pause: <path d="M8.5 5.5v13M15.5 5.5v13" />,
  skip: <path d="m6 5.5 8.5 6.5L6 18.5zM18 5.5v13" />,
  phone: <path d="M8.6 4H5.5A1.5 1.5 0 0 0 4 5.6C4.5 13.4 10.6 19.5 18.4 20a1.5 1.5 0 0 0 1.6-1.5v-3.1l-4.2-1.6-1.9 1.9a12 12 0 0 1-5.6-5.6l1.9-1.9z" />,
  help: <path d="M9.5 9.5a2.5 2.5 0 1 1 3.7 2.2c-.8.4-1.2 1-1.2 1.8M12 16.9v.1M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />,
  star: <path d="m12 4 2.5 5.1 5.6.8-4 4 .9 5.6-5-2.7-5 2.7.9-5.6-4-4 5.6-.8z" />,
  theme: <path d="M12 3.5v17a8.5 8.5 0 0 0 0-17ZM20.5 12a8.5 8.5 0 1 1-17 0 8.5 8.5 0 0 1 17 0Z" />,
  leaf: <path d="M5 19c0-8 5-14 14-14 0 9-6 14-14 14ZM5 19l7-7" />,
  globe: <path d="M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM3.5 9h17M3.5 15h17M12 3c-2.5 3-3.5 6-3.5 9s1 6 3.5 9M12 3c2.5 3 3.5 6 3.5 9s-1 6-3.5 9" />,
  receipt: <path d="M6 3.5h12v17l-2-1.3-2 1.3-2-1.3-2 1.3-2-1.3-2 1.3zM9 8h6M9 11.5h6M9 15h3.5" />,
  building: <path d="M5 20.5V5.5a1 1 0 0 1 1-1h8a1 1 0 0 1 1 1v15M15 10h3a1 1 0 0 1 1 1v9.5M3.5 20.5h17M8 8h1M11 8h1M8 11.5h1M11 11.5h1M8 15h1M11 15h1" />,
  camera: <path d="M4.5 7.5h3l1.5-2.5h6l1.5 2.5h3a1 1 0 0 1 1 1V18a1 1 0 0 1-1 1h-15a1 1 0 0 1-1-1V8.5a1 1 0 0 1 1-1ZM15.5 13a3.5 3.5 0 1 1-7 0 3.5 3.5 0 0 1 7 0Z" />,
  download: <path d="M12 4v11M7.5 10.5 12 15l4.5-4.5M5 19.5h14" />,
} satisfies Record<string, ReactNode>

export type IconName = keyof typeof paths

export const ICONS = Object.keys(paths) as IconName[]

/** 20 px, unless `className` has another size. */
export function Icon({ name, className = '' }: { name: IconName; className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className={`shrink-0 ${className.includes('size-') ? '' : 'size-5'} ${className}`}
    >
      {paths[name]}
    </svg>
  )
}

/** Two lit windows in one frame. */
export function Logo({ className = 'text-xl' }: { className?: string }) {
  return (
    <span translate="no" className={`inline-flex items-center gap-2 font-semibold tracking-tight ${className}`}>
      <svg viewBox="0 0 40 36" aria-hidden="true" className="h-[1.1em] w-auto">
        <path d="M1 35V10a9 9 0 0 1 18 0v25zM21 35V10a9 9 0 0 1 18 0v25z" className="fill-lamp" />
        <path d="M1 18.5h18M21 18.5h18" className="stroke-wall" strokeWidth="3" />
      </svg>
      Ertad
    </span>
  )
}
