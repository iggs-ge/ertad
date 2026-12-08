import type { ReactNode } from 'react'
import type { Drawing } from '../../api/types'

// Our own drawings, one for each category: flat shapes on a painted wall, seen from the front, light from the left. 64 px grid.
export const paths: Record<Exclude<Drawing, 'letter'>, ReactNode> = {
  // a sack of flour and a bottle of oil
  grains: (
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
  dairy: (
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
  electronics: (
    <>
      <path d="M22 46h20l4 9H18z" fill="#3a3350" />
      <rect x="5" y="13" width="54" height="35" rx="3" fill="#3a3350" />
      <rect x="9" y="17" width="46" height="27" fill="#7fb7d6" />
      <circle cx="42" cy="25" r="4" fill="#f7c548" />
      <path d="M9 38c6-8 10-12 14-12 6 0 9 10 16 10 5 0 8-4 16-3v11H9z" fill="#4f8a3c" />
      <path d="M9 44V41c8-4 16-4 24-1 7 2 14 2 22 0v4z" fill="#37692b" />
    </>
  ),
  // two potatoes and a carrot
  rootVeg: (
    <>
      <path d="M40 10c3 1 4 4 2 7L22 52c-2 3-5 3-6 1-1-1-1-3 0-5L35 13c1-2 3-3 5-3z" fill="#e8822f" />
      <path d="M40 10c3 1 4 4 2 7L22 52c-1 2-3 2-4 2l20-38c1-2 1-4 0-6z" fill="#c4641c" />
      <path d="M27 31l4 2M31 24l3 2M23 39l3 2" stroke="#a94f12" strokeWidth="1.6" strokeLinecap="round" />
      <path d="M40 10c0-4 3-7 7-6-1 3-3 5-5 6 3-2 7-2 9 1-3 1-6 1-9 0 1 3 0 5-2 6z" fill="#4f8a3c" />
      <path d="M31 42c5-4 14-4 18 1 3 4 1 10-5 12-7 2-15 0-16-5-1-3 1-6 3-8z" fill="#c99a62" />
      <path d="M46 41c4 3 5 9 0 13-4 2-9 2-13 1 7-1 13-6 13-14z" fill="#a87b45" />
      <path d="M44 28c5-3 12-2 14 3 2 5-2 9-7 10-6 1-11-1-11-6 0-3 2-5 4-7z" fill="#d4a86f" />
      <circle cx="36" cy="47" r="1.2" fill="#8a6131" />
      <circle cx="41" cy="51" r="1.2" fill="#8a6131" />
      <circle cx="50" cy="32" r="1.2" fill="#8a6131" />
    </>
  ),
  // an apple and a pear
  fruit: (
    <>
      <path d="M24 22c-6-3-15 0-16 10-1 11 6 22 12 22 3 0 4-1 5-1s2 1 5 1c6 0 13-11 12-22-1-10-10-13-16-10z" fill="#d63b2b" />
      <path d="M33 23c6 3 8 9 7 16-1 8-7 15-11 15-2 0-3-.5-4-1 7-2 12-14 8-30z" fill="#ad2a1e" />
      <path d="M25 22c0-5 1-9 4-12" stroke="#5a3a22" strokeWidth="2.4" strokeLinecap="round" fill="none" />
      <path d="M26 15c3-5 8-6 12-4-3 4-7 6-12 4z" fill="#4f8a3c" />
      <path d="M48 14c4 0 5 5 5 9 0 5 6 9 6 18 0 8-5 14-11 14s-11-6-11-14c0-9 6-13 6-18 0-4 1-9 5-9z" fill="#c9cf4a" />
      <path d="M52 19c1 5 7 10 7 22 0 7-5 13-11 14 5-4 8-14 4-36z" fill="#a4ab2c" />
      <path d="M48 14c0-3 1-5 3-7" stroke="#5a3a22" strokeWidth="2" strokeLinecap="round" fill="none" />
    </>
  ),
  // a jar of honey
  honey: (
    <>
      <rect x="16" y="9" width="32" height="9" rx="2.5" fill="#8a5a2b" />
      <path d="M14 18h36c2 3 3 6 3 10v20c0 5-3 8-8 8H19c-5 0-8-3-8-8V28c0-4 1-7 3-10z" fill="#f2a71b" />
      <path d="M44 18h6c2 3 3 6 3 10v20c0 5-3 8-8 8h-5c5-3 7-10 7-19 0-8-1-14-3-19z" fill="#d4870c" />
      <path d="M11 30h42v14H11z" fill="#fff8e8" />
      <path d="M28 33l4-2 4 2v4l-4 2-4-2zM24 39l4-2 4 2M36 39l-4-2" stroke="#d4870c" strokeWidth="1.8" strokeLinejoin="round" fill="none" />
      <path d="M18 18c0 4 1 6 3 6s2-3 2-6" fill="#d4870c" />
    </>
  ),
  // three eggs in a box
  eggs: (
    <>
      <path d="M17 18c4 0 7 6 7 11s-3 8-7 8-7-3-7-8 3-11 7-11zM32 14c5 0 8 7 8 13s-3 9-8 9-8-3-8-9 3-13 8-13zM47 18c4 0 7 6 7 11s-3 8-7 8-7-3-7-8 3-11 7-11z" fill="#f3c9a0" />
      <path d="M35 15c3 3 5 8 5 12 0 6-3 9-8 9-1 0-2 0-3-.5 6-2 8-11 6-20.5z" fill="#dda877" />
      <path d="M6 33h52l-4 19c-.5 2-2 3-4 3H14c-2 0-3.5-1-4-3z" fill="#bfa58a" />
      <path d="M6 33h52l-1 5H7z" fill="#a68b70" />
      <path d="M18 41v9M32 41v9M46 41v9" stroke="#a68b70" strokeWidth="2" strokeLinecap="round" />
    </>
  ),
  // logs and a gas cylinder
  fuel: (
    <>
      <rect x="40" y="10" width="8" height="6" rx="1.5" fill="#3a3350" />
      <path d="M36 16h16c3 0 5 2 5 5v31c0 2-2 4-4 4H35c-2 0-4-2-4-4V21c0-3 2-5 5-5z" fill="#d63b2b" />
      <path d="M50 16c3 0 7 2 7 5v31c0 2-2 4-4 4h-4c3-4 3-28 1-40z" fill="#ad2a1e" />
      <path d="M31 30h26v6H31z" fill="#fff" />
      <rect x="6" y="40" width="30" height="8" rx="4" fill="#9a6a3c" />
      <rect x="9" y="48" width="30" height="8" rx="4" fill="#80542b" />
      <rect x="4" y="32" width="26" height="8" rx="4" fill="#b07a45" />
      <circle cx="8" cy="36" r="3" fill="#e8c48f" />
      <circle cx="10" cy="44" r="3" fill="#e8c48f" />
      <circle cx="13" cy="52" r="3" fill="#e8c48f" />
    </>
  ),
  // a large bottle of water
  water: (
    <>
      <rect x="26" y="5" width="12" height="6" rx="1.5" fill="#2f6f94" />
      <path d="M27 11h10v4c6 2 11 6 11 13v23c0 3-2 6-6 6H22c-4 0-6-3-6-6V28c0-7 5-11 11-13z" fill="#cfe7f4" />
      <path d="M40 16c5 2 8 6 8 12v23c0 3-2 6-6 6h-6c6-4 7-30 4-41z" fill="#a9d1e8" />
      <path d="M16 33h32M16 45h32" stroke="#7fb7d6" strokeWidth="2.5" />
      <path d="M24 37c3-3 6-3 8 0s5 3 8 0" stroke="#2f6f94" strokeWidth="2" strokeLinecap="round" fill="none" />
    </>
  ),
  // a round festive bread and a jug of wine
  feast: (
    <>
      <path d="M44 14h8v6c4 2 7 6 7 12v17c0 4-3 7-7 7h-8c-4 0-7-3-7-7V32c0-6 3-10 7-12z" fill="#7a2a4a" />
      <path d="M52 20c4 2 7 6 7 12v17c0 4-3 7-7 7h-3c5-5 6-27 3-36z" fill="#5c1d37" />
      <path d="M43 14h10" stroke="#5c1d37" strokeWidth="3" strokeLinecap="round" />
      <ellipse cx="22" cy="44" rx="17" ry="11" fill="#d99a4e" />
      <path d="M33 37c4 3 6 7 4 11-2 4-9 7-15 7 8-2 13-9 11-18z" fill="#b97a33" />
      <path d="M12 41c3-3 6-3 9 0M21 39c3-3 6-3 9 0M16 47c3-3 6-3 9 0" stroke="#fbe2b6" strokeWidth="2" strokeLinecap="round" fill="none" />
    </>
  ),
  // a school bag and a pencil
  school: (
    <>
      <path d="M22 12h16c3 0 5 2 5 5v3H17v-3c0-3 2-5 5-5z" fill="#2f6f94" />
      <path d="M14 20h32c3 0 5 2 5 5v25c0 3-2 6-6 6H15c-4 0-6-3-6-6V25c0-3 2-5 5-5z" fill="#3d87b3" />
      <path d="M44 20c4 0 7 2 7 5v25c0 3-2 6-6 6h-3c4-5 4-30 2-36z" fill="#2f6f94" />
      <rect x="17" y="33" width="22" height="14" rx="3" fill="#2f6f94" />
      <path d="M17 38h22" stroke="#f7c548" strokeWidth="2.4" />
      <path d="M55 6l4 4-26 26-6 2 2-6z" fill="#eeb02f" />
      <path d="M55 6l4 4-3 3-4-4z" fill="#d63b2b" />
      <path d="M29 32l4 4-6 2z" fill="#f3d9b0" />
    </>
  ),
  // a boiler with a spanner: a visit to the home
  service: (
    <>
      <rect x="12" y="8" width="28" height="40" rx="4" fill="#eef1f3" />
      <path d="M33 8h3c2 0 4 2 4 4v32c0 2-2 4-4 4h-3c2-6 2-34 0-40z" fill="#c9d2d9" />
      <rect x="17" y="14" width="18" height="10" rx="2" fill="#3a3350" />
      <circle cx="22" cy="19" r="2.2" fill="#f7c548" />
      <path d="M27 19h5" stroke="#7fb7d6" strokeWidth="2" strokeLinecap="round" />
      <path d="M20 48v8M32 48v8" stroke="#8c99a3" strokeWidth="3" strokeLinecap="round" />
      <path d="M58 30c-1 4-5 6-9 5L37 47c-1 1.5-3.5 1.5-5 0-1.5-1.5-1.5-4 0-5l12-12c-1-4 1-8 5-9l1 5 3 1 4-3c1 1 1 3 1 5z" fill="#4c5a66" />
    </>
  ),
}
