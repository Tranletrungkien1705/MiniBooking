import React from 'react'
import { SuitePendingStage, useSuiteChrome, useSuiteMotionPolicy } from './suiteMotion.jsx'
import './bookingMotion.css'

// Mount with the actual workspace, never while the SSO gate has no header.
export function BookingChrome({ className, staff, children }) {
  const rootRef = useSuiteChrome(staff)
  const policy = useSuiteMotionPolicy()
  return <div ref={rootRef} className={staff ? className + ' mb-motion-root' : className} data-suite-motion-root={staff ? '' : undefined} data-booking-motion={staff ? ((policy & 2) ? 'on' : 'off') : undefined}>{children}</div>
}

export function BookingPending({ full = false, compact = false, scene = 'booking', label, announce = true }) {
  return <SuitePendingStage full={full} compact={compact} scene={scene} brand={full ? 'MiniBooking' : undefined} label={label} announce={announce} className="mb-pending" />
}
