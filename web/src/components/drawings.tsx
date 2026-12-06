import type { ReactNode } from 'react'
import type { Category } from '../api/types'

// Our own drawings, one for each category: flat shapes on a painted wall, seen from the front, light from the left. 64 px grid.
const drawings: Record<Category, ReactNode> = {
  // a sack of flour and a bottle of oil
  foodBasics: (
    <>
      <path d="M11 24c-3 8-4 20-2 27 1 3 4 4 8 4h12c4 0 7-1 8-4 2-7 1-19-2-27z" fill="#fff8e8" />
      <path d="M29 24h6c3 8 4 20 2 27-1 3-4 4-8 4h-4c5-8 6-21 4-31z" fill="#e6d3a8" />
      <path d="M12 15c4 2 7 1 11-1 4 2 8 3 11 1 1 3 0 6-2 9H14c-2-3-3-6-2-9z" fill="#fff8e8" />
      <path d="M13 23h20" stroke="#b5472f" strokeWidth="3" strokeLinecap="round" />
      <path d="M23 49V35M23 40c-4 0-5-2-5-5 3 0 5 1 5 5zM23 40c4 0 5-2 5-5-3 0-5 1-5 5zM23 46c-4 0-5-2-5-5 3 0 5 1 5 5zM23 46c4 0 5-2 5-5-3 0-5 1-5 5z" fill="#c08a2c" stroke="#c08a2c" strokeWidth="1.5" strokeLinejoin="round" />
      <path d="M45 13h6v9c0 3 5 5 5 11v18c0 2.5-1.5 4-4 4h-8c-2.5 0-4-1.5-4-4V33c0-6 5-8 5-11z" fill="#eeb02f" />
      <path d="M51 13v9c0 3 5 5 5 11v18c0 2.5-1.5 4-4 4h-4c3-3 3-18 1-24-1-4-1-12-1-18z" fill="#cf8d1a" />
      <rect x="44" y="9" width="8" height="6" rx="1.5" fill="#4a6b35" />
      <path d="M40 37h16v9H40z" fill="#fff8e8" />
    </>
  ),
  // an aubergine, a tomato
  freshProduce: (
    <>
      <path d="M47 14c5 3 6 9 2 14-5 6-7 8-12 17-5 10-17 14-24 8-6-6-3-16 6-21 9-4 12-7 17-13 3-5 7-7 11-5z" fill="#5f2858" />
      <path d="M41 19c-6 9-11 12-20 17-5 3-8 7-8 11" stroke="#9a5c90" strokeWidth="3" strokeLinecap="round" fill="none" />
      <path d="M36 19c1-5 5-8 10-8 1-3 2-5 5-6l3 3c-2 1-3 3-3 5 3 4 3 8 0 12-2-2-3-4-4-7-3 2-7 2-11 1z" fill="#4f8a3c" />
      <circle cx="45" cy="44" r="12.5" fill="#dd4b32" />
      <path d="M54 35.3A12.5 12.5 0 0 1 38 54.4c10-1 16-9 16-19.1z" fill="#b93522" />
      <path d="M45 35c-3-3-5-3-8-2 2 2 3 3 5 3-1 2-1 3 0 5 2-1 3-2 3.5-4 1.5 2 3 3 5 3 0-2-1-3-2-4 2 0 3-1 4-3-3-1-5 0-7.5 2z" fill="#4f8a3c" />
    </>
  ),
  // milk, an egg
  dairyBreakfast: (
    <>
      <path d="M17 12h14v9c0 4 5 6 5 13v17c0 2.5-1.5 4-4 4H16c-2.5 0-4-1.5-4-4V34c0-7 5-9 5-13z" fill="#ffffff" />
      <path d="M31 12v9c0 4 5 6 5 13v17c0 2.5-1.5 4-4 4h-5c4-5 4-18 2-24-2-5-2-12-2-19z" fill="#d3dfe8" />
      <rect x="15.5" y="7" width="17" height="7" rx="2" fill="#2f6f94" />
      <path d="M12 36h24v10H12z" fill="#2f6f94" />
      <path d="M17 41c2-2.5 4-2.5 6 0s4 2.5 6 0" stroke="#fff" strokeWidth="2" strokeLinecap="round" fill="none" />
      <path d="M48 33c5 0 9 8 9 13.5S53 55 48 55s-9-3-9-8.5S43 33 48 33z" fill="#f3c9a0" />
      <path d="M52 35c3 3 5 8 5 11.5C57 52 53 55 48 55c-2 0-3.5-.5-5-1.2C51 52 54 45 52 35z" fill="#dda877" />
    </>
  ),
  // a spray bottle, bubbles
  cleaning: (
    <>
      <path d="M24 25h14c1 5 7 8 7 15v11c0 2.5-1.5 4-4 4H21c-2.5 0-4-1.5-4-4V40c0-7 6-10 7-15z" fill="#2c8f86" />
      <path d="M38 25c1 5 7 8 7 15v11c0 2.5-1.5 4-4 4h-5c4-5 4-15 1-20-2-4-3-6-3-10z" fill="#1f6f68" />
      <rect x="25" y="19" width="12" height="7" fill="#fff" />
      <path d="M20 9h16c5 0 8 2 9 6l-8 5H24c0-3-1-4-4-5z" fill="#eeb02f" />
      <path d="M25 19c0 4-1 6-5 8l-1-3c2-1 2-3 2-5z" fill="#cf8d1a" />
      <path d="M17 41h28v8H17z" fill="#fff" />
      <circle cx="10" cy="12" r="4" fill="#fff" />
      <circle cx="13" cy="22" r="2.5" fill="#fff" />
      <circle cx="53" cy="28" r="5" fill="#fff" />
      <circle cx="55" cy="39" r="2.5" fill="#fff" />
    </>
  ),
  // a baby bottle
  baby: (
    <>
      <path d="M28 15c0-3 0-8 4-8s4 5 4 8c4 1 6 3 6 7H22c0-4 2-6 6-7z" fill="#eeb07e" />
      <rect x="19" y="20" width="26" height="8" rx="2.5" fill="#b8506a" />
      <path d="M21 28h22v23c0 3-2 5-5 5H26c-3 0-5-2-5-5z" fill="#ffffff" />
      <path d="M21 37h22v14c0 3-2 5-5 5H26c-3 0-5-2-5-5z" fill="#fbe9cf" />
      <path d="M38 28h5v23c0 3-2 5-5 5h-4c3-3 4-18 4-28z" fill="#e7cdb9" />
      <path d="M25 34h6M25 40h8M25 46h6" stroke="#b8506a" strokeWidth="2.2" strokeLinecap="round" />
      <path d="M53 40c2-3 6-1 5 2-.5 2-3 4-5 5-2-1-4.5-3-5-5-1-3 3-5 5-2zM11 22c1.5-2.2 4.5-.8 3.8 1.5-.4 1.5-2.3 3-3.8 3.7-1.5-.7-3.4-2.2-3.8-3.7C6.5 21.2 9.5 19.8 11 22z" fill="#b8506a" />
    </>
  ),
  // a cat
  pets: (
    <>
      <path d="M47 53c8-1 11-8 8-15-1-3 2-5 4-2 5 9 0 20-11 21z" fill="#4c3a35" />
      <path d="M22 31h18c7 5 10 14 9 21-.5 3-2 4-5 4H19c-3 0-4.5-1-5-4-1-7 1-16 8-21z" fill="#5d4740" />
      <path d="M15 9c4 1 7 3 9 5 4-1 8-1 12 0 2-2 5-4 9-5 2 6 2 11 1 16-1 8-7 13-16 13s-15-5-16-13c-1-5-1-10 1-16z" fill="#5d4740" />
      <path d="M18 13c2 1 3 2 4 3-2 1-3 2-4 4zM42 13c-2 1-3 2-4 3 2 1 3 2 4 4z" fill="#e8a58a" />
      <path d="M30 28c5 0 8 2 8 5s-4 5-8 5-8-2-8-5 3-5 8-5z" fill="#fff2e3" />
      <path d="M24 42c4 3 8 3 12 0 2 5 2 10 0 14H24c-2-4-2-9 0-14z" fill="#fff2e3" />
      <circle cx="23" cy="24" r="2.6" fill="#f7c548" />
      <circle cx="37" cy="24" r="2.6" fill="#f7c548" />
      <path d="M23 22v4M37 22v4" stroke="#2b1729" strokeWidth="1.8" strokeLinecap="round" />
      <path d="M28 29.5h4l-2 2.2z" fill="#b5472f" />
      <path d="M30 31.5v1.5" stroke="#b5472f" strokeWidth="1.3" strokeLinecap="round" />
    </>
  ),
  // a television
  homeElectronics: (
    <>
      <path d="M22 46h20l4 9H18z" fill="#3a3350" />
      <rect x="5" y="13" width="54" height="35" rx="3" fill="#3a3350" />
      <rect x="9" y="17" width="46" height="27" fill="#7fb7d6" />
      <circle cx="42" cy="25" r="4" fill="#f7c548" />
      <path d="M9 38c6-8 10-12 14-12 6 0 9 10 16 10 5 0 8-4 16-3v11H9z" fill="#4f8a3c" />
      <path d="M9 44V41c8-4 16-4 24-1 7 2 14 2 22 0v4z" fill="#37692b" />
    </>
  ),
}

/** Says at a glance what kind of product it is. The name always stands beside it, so it is silent for screen readers. */
export function CategoryTile({ category, className = 'size-14' }: { category: Category; className?: string }) {
  return (
    <span aria-hidden="true" style={{ background: `var(--tile-${category})` }} className={`grid shrink-0 place-items-center overflow-hidden rounded-lg ${className}`}>
      <svg viewBox="0 0 64 64" className="size-[82%]">
        {drawings[category]}
      </svg>
    </span>
  )
}
