import type { ReactNode } from 'react'

export interface SplitScreenProps {
  art: ReactNode
  children: ReactNode
}

export function SplitScreen({ art, children }: SplitScreenProps) {
  return (
    <div className="flex min-h-screen flex-col wide:grid wide:grid-cols-2">
      <div className="flex flex-col bg-art px-4 py-6 wide:p-10">
        <span className="font-display text-heading font-extrabold">DM Auth</span>
        <div className="flex flex-1 flex-col justify-center py-6">{art}</div>
      </div>
      <main className="flex flex-1 flex-col items-center justify-center px-4 py-8 wide:p-10">
        <div className="w-full max-w-md">{children}</div>
      </main>
    </div>
  )
}
