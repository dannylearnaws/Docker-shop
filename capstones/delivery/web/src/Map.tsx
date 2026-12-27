import { useEffect, useState } from 'react'
import type { Position } from './useTracking'

type Point = { x: number; y: number }

export function Map({ position }: { position: Position | null }) {
  const [streets, setStreets] = useState<Point[]>([])

  useEffect(() => {
    fetch('/api/streets').then(r => (r.ok ? r.json() : [])).then(setStreets)
  }, [])

  if (streets.length === 0) return null
  const line = streets.map(p => `${p.x},${p.y}`).join(' ')
  const home = streets[streets.length - 1]

  return (
    <svg viewBox="0 0 100 60" role="img" aria-label="Map with the driver">
      <rect width="100" height="60" rx="3" fill="#d9f5dd" />
      {[[16, 6, 16, 18], [46, 20, 18, 14], [14, 38, 30, 16], [76, 8, 18, 24], [50, 44, 22, 12]].map(([x, y, w, h]) => (
        <rect key={`${x}-${y}`} x={x} y={y} width={w} height={h} rx="2" fill="#a9dfb2" />
      ))}
      <polyline points={line} fill="none" stroke="#ffffff" strokeWidth="5" strokeLinejoin="round" strokeLinecap="round" />
      <polyline points={line} fill="none" stroke="#ffc93c" strokeWidth="0.8" strokeDasharray="2 2" />
      <circle cx={streets[0].x} cy={streets[0].y} r="3.6" fill="#ff5d4d" />
      <path d={`M${home.x - 4} ${home.y} l4 -4.5 l4 4.5 v4.5 h-8z`} fill="#2478ff" />
      {position && (
        <g style={{ transform: `translate(${position.x}px, ${position.y}px)`, transition: 'transform .4s linear' }}>
          <circle r="3.4" fill="#5b2be0" />
          <circle r="1.5" fill="#ffc93c" />
        </g>
      )}
    </svg>
  )
}
