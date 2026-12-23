import { useEffect, useId, useRef, useState } from 'react'
import type { KeyboardEvent, MouseEvent } from 'react'
import { useForm, useFieldArray } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { isAxiosError } from 'axios'
import { clientApi } from '../api/clientApi'
import { apiErrorMessage } from '../api/errorMessage'
import type { RegisterClientResponse } from '../types/client'

const AVAILABLE_SCOPES = ['openid', 'profile', 'email', 'offline_access']

const schema = z.object({
  clientName: z.string().min(1, 'Name is required').max(200, 'Name must be 200 characters or fewer'),
  clientType: z.enum(['Public', 'Confidential']),
  redirectUris: z
    .array(z.object({ value: z.string().url('Must be a valid URL') }))
    .min(1, 'At least one redirect URI is required'),
  allowedScopes: z.array(z.string()).min(1, 'Select at least one scope'),
})

type FormValues = z.infer<typeof schema>

function SecretModal({
  result,
  onClose,
}: {
  result: RegisterClientResponse
  onClose: () => void
}) {
  const headingId = useId()
  const descriptionId = useId()
  const dialogRef = useRef<HTMLDivElement>(null)
  const firstCopyRef = useRef<HTMLButtonElement>(null)
  const doneRef = useRef<HTMLButtonElement>(null)
  const latestCopyAttempt = useRef(0)
  // An object rather than the bare key, so copying the same value again restarts the timer below.
  const [copied, setCopied] = useState<{ key: string } | null>(null)
  const [copyFailed, setCopyFailed] = useState(false)

  // The dialog itself takes focus, not a button, so a stray Enter cannot press Done and lose the secret.
  useEffect(() => {
    dialogRef.current?.focus()
  }, [])

  useEffect(() => {
    if (copied === null) return
    const timer = setTimeout(() => setCopied(null), 2000)
    return () => clearTimeout(timer)
  }, [copied])

  const copy = async (value: string, key: string) => {
    const attempt = ++latestCopyAttempt.current
    // An alert still on screen would read as the result of this copy.
    setCopyFailed(false)
    let succeeded = false
    try {
      // navigator.clipboard is undefined on an insecure origin; the TypeError counts as a failed copy.
      await navigator.clipboard.writeText(value)
      succeeded = true
    } catch {
      // Reported below through copyFailed.
    }
    // Only the most recent press decides what the dialog reports.
    if (attempt !== latestCopyAttempt.current) return
    setCopied(succeeded ? { key } : null)
    setCopyFailed(!succeeded)
  }

  // Escape closes the dialog only when there is no secret to lose; Tab and Shift+Tab
  // cycle between its buttons so keyboard focus stays inside it while it is open.
  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Escape' && !result.clientSecret) {
      event.preventDefault()
      onClose()
    } else if (event.key === 'Tab') {
      const focused = document.activeElement
      if (event.shiftKey && (focused === firstCopyRef.current || focused === dialogRef.current)) {
        event.preventDefault()
        doneRef.current?.focus()
      } else if (!event.shiftKey && focused === doneRef.current) {
        event.preventDefault()
        firstCopyRef.current?.focus()
      }
    }
  }

  // A press on the overlay would otherwise move focus out of the dialog.
  const handleOverlayMouseDown = (event: MouseEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) event.preventDefault()
  }

  return (
    <div
      data-testid="dialog-overlay"
      onMouseDown={handleOverlayMouseDown}
      className="fixed inset-0 z-50 flex items-center justify-center bg-page/80 px-4"
    >
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={headingId}
        aria-describedby={descriptionId}
        tabIndex={-1}
        onKeyDown={handleKeyDown}
        className="panel w-full max-w-md"
      >
        <h2 id={headingId} className="heading mb-1">Client registered</h2>
        <p id={descriptionId} className="mb-5 text-muted">
          {result.clientSecret
            ? 'Save your client secret now — it will not be shown again.'
            : 'Your client has been registered.'}
        </p>

        <div className="flex flex-col gap-4">
          <div>
            <p className="mb-1 text-small font-semibold text-muted">Client ID</p>
            <div className="flex items-center gap-2 rounded-field border border-line bg-page px-3">
              <code className="flex-1 py-2 font-mono text-small wrap-anywhere select-all">{result.oAuthClientId}</code>
              <button
                ref={firstCopyRef}
                type="button"
                onClick={() => copy(result.oAuthClientId, 'id')}
                className="link min-h-11 shrink-0 px-1"
              >
                {copied?.key === 'id' ? 'Copied!' : 'Copy'}
              </button>
            </div>
          </div>

          {result.clientSecret && (
            <div>
              <p className="mb-1 text-small font-semibold text-muted">Client secret</p>
              <div className="flex items-center gap-2 rounded-field border border-accent bg-page px-3">
                <code className="flex-1 py-2 font-mono text-small wrap-anywhere select-all">{result.clientSecret}</code>
                <button
                  type="button"
                  onClick={() => copy(result.clientSecret!, 'secret')}
                  className="link min-h-11 shrink-0 px-1"
                >
                  {copied?.key === 'secret' ? 'Copied!' : 'Copy'}
                </button>
              </div>
            </div>
          )}
        </div>

        {copyFailed ? (
          <p role="alert" className="banner-danger mt-4">
            Could not copy. Select the value and copy it by hand.
          </p>
        ) : null}

        <button
          ref={doneRef}
          type="button"
          onClick={onClose}
          className="btn-primary mt-6 w-full"
        >
          Done
        </button>
      </div>
    </div>
  )
}

export function ClientCreatePage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [createdClient, setCreatedClient] = useState<RegisterClientResponse | null>(null)

  const {
    register,
    control,
    handleSubmit,
    watch,
    setValue,
    setError,
    formState: { errors },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      clientName: '',
      clientType: 'Public',
      redirectUris: [{ value: '' }],
      allowedScopes: ['openid'],
    },
  })

  const { fields, append, remove } = useFieldArray({ control, name: 'redirectUris' })
  const selectedScopes = watch('allowedScopes')

  const create = useMutation({
    mutationFn: (values: FormValues) =>
      clientApi.createClient({
        clientName: values.clientName,
        clientType: values.clientType,
        redirectUris: values.redirectUris.map(u => u.value),
        allowedScopes: values.allowedScopes,
      }),
    onSuccess: response => {
      queryClient.invalidateQueries({ queryKey: ['clients'] })
      setCreatedClient(response.data)
    },
    onError: error => {
      const fallback = isAxiosError(error) ? 'Failed to register client.' : 'Something went wrong.'
      setError('root', { message: apiErrorMessage(error, fallback) })
    },
  })

  const toggleScope = (scope: string) => {
    const next = selectedScopes.includes(scope)
      ? selectedScopes.filter(s => s !== scope)
      : [...selectedScopes, scope]
    setValue('allowedScopes', next, { shouldValidate: true })
  }

  const handleModalClose = () => {
    navigate(`/clients/${createdClient!.clientId}`)
  }

  return (
    <>
      {createdClient && <SecretModal result={createdClient} onClose={handleModalClose} />}

      <div className="flex flex-col gap-6">
        <div>
          <h1 className="title">New client</h1>
          <p className="mt-1 text-muted">Register an OAuth 2.0 client application.</p>
        </div>

        <form onSubmit={handleSubmit(values => create.mutate(values))} noValidate className="flex flex-col gap-6">
          <div className="grid grid-cols-1 gap-6 wide:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
            <div className="flex flex-col gap-6">
              <div className="panel">
                <h2 className="heading mb-3">
                  <label htmlFor="clientName">Name</label>
                </h2>
                <input
                  {...register('clientName')}
                  id="clientName"
                  type="text"
                  placeholder="My Application"
                  className="field"
                />
                {errors.clientName && (
                  <p className="field-error">{errors.clientName.message}</p>
                )}
              </div>

              <div className="panel">
                <h2 className="heading mb-3">Redirect URIs</h2>
                <div className="flex flex-col gap-2">
                  {fields.map((field, index) => (
                    <div key={field.id} className="flex items-center gap-2">
                      <input
                        {...register(`redirectUris.${index}.value`)}
                        type="url"
                        aria-label={`Redirect URI ${index + 1}`}
                        placeholder="https://example.com/callback"
                        className="field min-w-0 flex-1"
                      />
                      {fields.length > 1 && (
                        <button
                          type="button"
                          onClick={() => remove(index)}
                          className="inline-flex size-11 shrink-0 items-center justify-center rounded-full text-muted transition-colors hover:bg-art hover:text-ink"
                          aria-label="Remove"
                        >
                          <svg className="size-4" fill="none" viewBox="0 0 24 24" strokeWidth={2} stroke="currentColor">
                            <path strokeLinecap="round" strokeLinejoin="round" d="M6 18 18 6M6 6l12 12" />
                          </svg>
                        </button>
                      )}
                    </div>
                  ))}
                  {errors.redirectUris && !Array.isArray(errors.redirectUris) && (
                    <p className="field-error">{errors.redirectUris.message}</p>
                  )}
                  {Array.isArray(errors.redirectUris) &&
                    errors.redirectUris.map((err, i) =>
                      err?.value ? (
                        <p key={i} className="field-error">URI {i + 1}: {err.value.message}</p>
                      ) : null
                    )}
                </div>
                <button
                  type="button"
                  onClick={() => append({ value: '' })}
                  className="link mt-2 min-h-11"
                >
                  + Add redirect URI
                </button>
              </div>
            </div>

            <div className="flex flex-col gap-6">
              <div className="panel">
                <h2 className="heading mb-3">Client type</h2>
                <div className="flex flex-col gap-3">
                  {(['Public', 'Confidential'] as const).map(type => (
                    <label key={type} className="flex cursor-pointer items-start gap-3">
                      <input
                        {...register('clientType')}
                        type="radio"
                        value={type}
                        className="mt-1 size-4 shrink-0"
                      />
                      <div>
                        <p className="font-semibold">{type}</p>
                        <p className="text-small text-muted">
                          {type === 'Public'
                            ? 'Cannot securely store a secret (SPA, mobile app). Uses PKCE only.'
                            : 'Can securely store a secret (server-side app). Receives a client_secret on registration.'}
                        </p>
                      </div>
                    </label>
                  ))}
                </div>
                {errors.clientType && (
                  <p className="field-error">{errors.clientType.message}</p>
                )}
              </div>

              <div className="panel">
                <h2 className="heading mb-2">Allowed scopes</h2>
                <div className="flex flex-col">
                  {AVAILABLE_SCOPES.map(scope => (
                    <label key={scope} className="flex min-h-11 cursor-pointer items-center gap-3">
                      <input
                        type="checkbox"
                        checked={selectedScopes.includes(scope)}
                        onChange={() => toggleScope(scope)}
                        className="size-4 shrink-0"
                      />
                      <span>{scope}</span>
                    </label>
                  ))}
                </div>
                {errors.allowedScopes && (
                  <p className="field-error">{errors.allowedScopes.message}</p>
                )}
              </div>
            </div>
          </div>

          {errors.root && (
            <p role="alert" className="banner-danger">
              {errors.root.message}
            </p>
          )}

          <div className="flex flex-wrap gap-3">
            <button
              type="submit"
              disabled={create.isPending}
              className="btn-primary"
            >
              {create.isPending ? 'Registering…' : 'Register client'}
            </button>
            <button
              type="button"
              onClick={() => navigate('/clients')}
              className="btn-quiet"
            >
              Cancel
            </button>
          </div>
        </form>
      </div>
    </>
  )
}
