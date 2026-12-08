import type { CalendarEvent, Time } from '../api/types'

// M-11 "Add to my calendar": an .ics file made in the browser from `CalendarEvent` of the answer (TECHNICAL.md 14.1).
// Only the fields of the event go in: the product, the time and the place. Nothing is sent anywhere.

/** 2026-12-26T13:00:00Z → 20261226T130000Z */
const stamp = (value: Time) => new Date(value).toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, '')

/** RFC 5545 text: backslash, semicolon, comma and line breaks escaped. */
const text = (value: string) => value.replace(/\\/g, '\\\\').replace(/;/g, '\\;').replace(/,/g, '\\,').replace(/\r?\n/g, '\\n')

/** Lines longer than 75 characters go on with a space at the start of the next line. */
function fold(line: string) {
  const parts: string[] = []
  for (let rest = line; rest.length > 0; rest = rest.slice(73)) parts.push(rest.slice(0, 73))
  return parts.join('\r\n ')
}

export function icsOf(event: CalendarEvent, now: Time = new Date().toISOString()) {
  const lines = [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//Ertad//Add to my calendar//EN',
    'CALSCALE:GREGORIAN',
    'BEGIN:VEVENT',
    `UID:${stamp(event.start)}-${stamp(event.end)}-${event.title.replace(/[^A-Za-z0-9]+/g, '-').toLowerCase()}@ertad.local`,
    `DTSTAMP:${stamp(now)}`,
    `DTSTART:${stamp(event.start)}`,
    `DTEND:${stamp(event.end)}`,
    `SUMMARY:${text(event.title)}`,
    ...(event.place ? [`LOCATION:${text(event.place)}`] : []),
    `DESCRIPTION:${text(event.note)}`,
    'END:VEVENT',
    'END:VCALENDAR',
  ]
  return lines.map(fold).join('\r\n') + '\r\n'
}

/** "Ertad Sat 26 Dec potatoes.ics" without characters a file name may not have. */
export const icsName = (event: CalendarEvent) => `${event.title.replace(/[\\/:*?"<>|]+/g, ' ').trim() || 'Ertad'}.ics`

/** Saves the file through the browser; the calendar app of this computer opens it. */
export function saveIcs(event: CalendarEvent) {
  const url = URL.createObjectURL(new Blob([icsOf(event)], { type: 'text/calendar;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = icsName(event)
  document.body.append(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
