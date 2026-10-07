import { useEffect, useState } from 'react'
import { isAxiosError } from 'axios'
import { toast } from 'react-toastify'
import { getUsage, getUsageById } from '../../services/UsageService'
import type { Usage as UsageData, UsageDetail } from '../../services/UsageService'
import './styles.css'

const PERIODS = [
  { days: 1, label: 'Today' },
  { days: 7, label: '7 days' },
  { days: 30, label: '30 days' },
  { days: 90, label: '90 days' },
]

const DEFAULT_DAYS = 30

const numberFormat = new Intl.NumberFormat()

const formatCost = (cost: number | null): string => (cost === null ? '—' : `$${cost.toFixed(6)}`)

const formatTokens = (tokens: number | null): string => (tokens === null ? '—' : numberFormat.format(tokens))

const formatDateTime = (isoDate: string): string => new Date(isoDate).toLocaleString()

const formatDuration = (durationMs: number): string => `${(durationMs / 1000).toFixed(1)} s`

const getErrorMessage = (error: unknown, fallback: string): string => {
  if (isAxiosError<{ detail?: string }>(error) && error.response?.data?.detail) {
    return error.response.data.detail
  }
  return fallback
}

export function Usage() {
  const [days, setDays] = useState<number>(DEFAULT_DAYS)
  const [usage, setUsage] = useState<UsageData | null>(null)
  const [isLoading, setIsLoading] = useState<boolean>(true)
  const [loadError, setLoadError] = useState<string>('')
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [detail, setDetail] = useState<UsageDetail | null>(null)
  const [isDetailLoading, setIsDetailLoading] = useState<boolean>(false)
  const [detailError, setDetailError] = useState<string>('')

  useEffect(() => {
    let isCurrent = true

    const loadUsage = async () => {
      setIsLoading(true)
      setLoadError('')
      try {
        const data = await getUsage(days)
        if (isCurrent) setUsage(data)
      } catch (error) {
        if (isCurrent) setLoadError(getErrorMessage(error, 'Failed to load the usage.'))
      } finally {
        if (isCurrent) setIsLoading(false)
      }
    }

    loadUsage()
    return () => {
      isCurrent = false
    }
  }, [days])

  useEffect(() => {
    if (selectedId === null) return
    let isCurrent = true

    const loadDetail = async () => {
      setIsDetailLoading(true)
      setDetailError('')
      setDetail(null)
      try {
        const data = await getUsageById(selectedId)
        if (isCurrent) setDetail(data)
      } catch (error) {
        if (isCurrent) setDetailError(getErrorMessage(error, 'Failed to load the call.'))
      } finally {
        if (isCurrent) setIsDetailLoading(false)
      }
    }

    loadDetail()
    return () => {
      isCurrent = false
    }
  }, [selectedId])

  const handleCopyClick = async () => {
    if (!detail?.comment) return
    try {
      await navigator.clipboard.writeText(detail.comment)
      toast.success('Comment copied to clipboard!')
    } catch {
      toast.error('Failed to copy to clipboard')
    }
  }

  const renderDetail = () => {
    if (selectedId === null) return <p className="usage-status">Select a call to see its details.</p>
    if (isDetailLoading) return <p className="usage-status" role="status">Loading call...</p>
    if (detailError) return <p className="usage-status usage-error" role="alert">{detailError}</p>
    if (!detail) return null

    return (
      <>
        <h3>Input</h3>
        <dl className="usage-fields">
          <dt>Post text</dt>
          <dd className="usage-text">{detail.text}</dd>
          <dt>Tone</dt>
          <dd>{detail.tone ?? '—'}</dd>
          <dt>Observations</dt>
          <dd className="usage-text">{detail.observations || '—'}</dd>
        </dl>

        <h3>Output</h3>
        {detail.succeeded ? (
          <>
            <p className="usage-text">{detail.comment}</p>
            <button
              type="button"
              className="usage-copy"
              onClick={handleCopyClick}
              disabled={!detail.comment}
              aria-label="Copy to clipboard"
              title="Copy to clipboard"
            >
              📋
            </button>
          </>
        ) : (
          <p className="usage-error" role="alert">{detail.errorMessage ?? 'The call failed.'}</p>
        )}
      </>
    )
  }

  const renderUsage = () => {
    if (isLoading) return <p className="usage-status" role="status">Loading usage...</p>
    if (loadError) return <p className="usage-status usage-error" role="alert">{loadError}</p>
    if (!usage) return null

    const { totals, recent } = usage

    return (
      <>
        <dl className="usage-totals">
          <div className="usage-tile">
            <dt>Calls</dt>
            <dd>{numberFormat.format(totals.calls)}</dd>
          </div>
          <div className="usage-tile">
            <dt>Failed</dt>
            <dd>{numberFormat.format(totals.failed)}</dd>
          </div>
          <div className="usage-tile">
            <dt>Tokens in / out</dt>
            <dd>{formatTokens(totals.inputTokens)} / {formatTokens(totals.outputTokens)}</dd>
          </div>
          <div className="usage-tile">
            <dt>Cost (USD)</dt>
            <dd>{formatCost(totals.cost)}</dd>
          </div>
        </dl>

        <div className="usage-content">
          <section className="usage-recent" aria-label="Recent calls">
            {recent.length === 0 ? (
              <p className="usage-status">No calls in this period.</p>
            ) : (
              <div className="usage-table-wrapper">
                <table className="usage-table">
                  <thead>
                    <tr>
                      <th scope="col">Date</th>
                      <th scope="col">Tone</th>
                      <th scope="col">Tokens in</th>
                      <th scope="col">Tokens out</th>
                      <th scope="col">Cost</th>
                      <th scope="col">Duration</th>
                      <th scope="col">Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    {recent.map(item => (
                      <tr
                        key={item.id}
                        className={item.id === selectedId ? 'usage-row usage-row-selected' : 'usage-row'}
                      >
                        <td>
                          <button
                            type="button"
                            className="usage-row-button"
                            aria-pressed={item.id === selectedId}
                            onClick={() => setSelectedId(item.id)}
                          >
                            {formatDateTime(item.createdAt)}
                          </button>
                        </td>
                        <td>{item.tone ?? '—'}</td>
                        <td>{formatTokens(item.inputTokens)}</td>
                        <td>{formatTokens(item.outputTokens)}</td>
                        <td>{formatCost(item.cost)}</td>
                        <td>{formatDuration(item.durationMs)}</td>
                        <td
                          className={item.succeeded ? 'usage-ok' : 'usage-error'}
                          title={item.errorMessage ?? undefined}
                        >
                          <span aria-label={item.succeeded ? 'Succeeded' : 'Failed'}>
                            {item.succeeded ? '✓' : '✗'}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="usage-detail" aria-label="Call details" aria-live="polite">
            {renderDetail()}
          </section>
        </div>
      </>
    )
  }

  return (
    <div className="usage-page">
      <div className="usage-header">
        <h2>Usage</h2>
        <div className="usage-period">
          <label htmlFor="usage-period">Period</label>
          <select id="usage-period" value={days} onChange={event => setDays(Number(event.target.value))}>
            {PERIODS.map(period => (
              <option key={period.days} value={period.days}>{period.label}</option>
            ))}
          </select>
        </div>
      </div>
      {renderUsage()}
    </div>
  )
}
