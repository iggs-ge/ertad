import { Component, type ReactNode } from 'react'
import { ErrorState } from './ui'

/** A page that breaks must not take the menu with it. Give it the path as `key`, so that the next page starts fresh. */
export class ErrorBoundary extends Component<{ children: ReactNode }, { error: unknown }> {
  state = { error: null }
  static getDerivedStateFromError(error: unknown) {
    return { error }
  }
  render() {
    return this.state.error ? <ErrorState error={this.state.error} onRetry={() => window.location.reload()} /> : this.props.children
  }
}
