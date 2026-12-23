import { useId, useRef, useState } from 'react'
import type { KeyboardEvent } from 'react'
import { useParams, useNavigate } from 'react-router-dom'

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm, useFieldArray } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { isAxiosError } from 'axios'

import { clientApi } from '../api/clientApi'
import { apiErrorMessage } from '../api/errorMessage'

const AVAILABLE_SCOPES = ['openid', 'profile', 'email', 'offline_access']

const schema = z.object({
  clientName: z.string().min(1, 'Name is required').max(200, 'Name must be 200 characters or fewer'),
  redirectUris: z
    .array(z.object({ value: z.string().url('Must be a valid URL') }))
    .min(1, 'At least one redirect URI is required'),
  allowedScopes: z.array(z.string()).min(1, 'Select at least one scope'),
})

type FormValues = z.infer<typeof schema>

function DeleteConfirmModal({
  clientName,
  onConfirm,
  onCancel,
  isPending,
  errorMessage,
}: {
  clientName: string
  onConfirm: () => void
  onCancel: () => void
  isPending: boolean
  errorMessage: string | null
}) {
  const headingId = useId()
  const descriptionId = useId()
  const confirmRef = useRef<HTMLButtonElement>(null)
  const cancelRef = useRef<HTMLButtonElement>(null)

  // Escape closes the dialog; Tab and Shift+Tab cycle between its two buttons so
  // keyboard focus stays inside it while it is open.
  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Escape' && !isPending) {
      event.preventDefault()
      onCancel()
    } else if (event.key === 'Tab') {
      const target = event.shiftKey ? cancelRef.current : confirmRef.current
      const edge = event.shiftKey ? confirmRef.current : cancelRef.current
      if (document.activeElement === edge && target !== null && !target.disabled) {
        event.preventDefault()
        target.focus()
      }
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-page/80 px-4">
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={headingId}
        aria-describedby={descriptionId}
        onKeyDown={handleKeyDown}
        className="panel w-full max-w-sm"
      >
        <h2 id={headingId} className="heading mb-2">Delete client permanently?</h2>
        <p id={descriptionId} className="mb-5 text-muted">
          <span className="font-semibold wrap-anywhere text-ink">{clientName}</span> will be permanently deleted
          together with its consents, authorization codes and refresh tokens. This cannot be undone.
        </p>
        {errorMessage !== null ? (
          <p role="alert" className="banner-danger mb-4">
            {errorMessage}
          </p>
        ) : null}
        <div className="flex gap-3">
          <button
            ref={confirmRef}
            type="button"
            onClick={onConfirm}
            disabled={isPending}
            className="btn-danger flex-1"
          >
            {isPending ? 'Deleting…' : 'Delete'}
          </button>
          <button
            ref={cancelRef}
            type="button"
            onClick={onCancel}
            disabled={isPending}
            autoFocus
            className="btn-quiet flex-1"
          >
            Cancel
          </button>
        </div>
      </div>
    </div>
  )
}

export function ClientDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [showDeleteModal, setShowDeleteModal] = useState(false)
  const dangerZoneHeadingRef = useRef<HTMLHeadingElement>(null)
  const deleteTriggerRef = useRef<HTMLButtonElement>(null)

  const { data: client, isLoading, isError } = useQuery({
    queryKey: ['clients', id],
    queryFn: () => clientApi.getClient(id!).then(r => r.data),
    enabled: !!id,
  })

  const {
    register,
    control,
    handleSubmit,
    watch,
    setValue,
    setError,
    reset,
    formState: { errors, isDirty },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    values: client
      ? {
          clientName: client.clientName,
          redirectUris: client.redirectUris.map(uri => ({ value: uri })),
          allowedScopes: [...client.allowedScopes],
        }
      : undefined,
  })

  const { fields, append, remove } = useFieldArray({ control, name: 'redirectUris' })
  const selectedScopes = watch('allowedScopes') ?? []

  const update = useMutation({
    mutationFn: (values: FormValues) =>
      clientApi.updateClient(id!, {
        clientName: values.clientName,
        redirectUris: values.redirectUris.map(u => u.value),
        allowedScopes: values.allowedScopes,
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['clients'] })
      queryClient.invalidateQueries({ queryKey: ['clients', id] })
      reset(undefined, { keepValues: true })
    },
    onError: error => {
      const fallback = isAxiosError(error) ? 'Failed to update client.' : 'Something went wrong.'
      setError('root', { message: apiErrorMessage(error, fallback) })
    },
  })

  const remove_ = useMutation({
    mutationFn: () => clientApi.deleteClient(id!),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['clients'] })
      queryClient.invalidateQueries({ queryKey: ['clients', id] })
      navigate('/clients')
    },
  })

  const deactivate = useMutation({
    mutationFn: () => clientApi.deactivateClient(id!),
    onSuccess: () => {
      dangerZoneHeadingRef.current?.focus()
      queryClient.invalidateQueries({ queryKey: ['clients'] })
      queryClient.invalidateQueries({ queryKey: ['clients', id] })
    },
  })

  const reactivate = useMutation({
    mutationFn: () => clientApi.reactivateClient(id!),
    onSuccess: () => {
      dangerZoneHeadingRef.current?.focus()
      queryClient.invalidateQueries({ queryKey: ['clients'] })
      queryClient.invalidateQueries({ queryKey: ['clients', id] })
    },
  })

  const isChangingStatus = deactivate.isPending || reactivate.isPending

  const statusErrorMessage = deactivate.isError
    ? apiErrorMessage(deactivate.error, 'Failed to deactivate client.')
    : reactivate.isError
      ? apiErrorMessage(reactivate.error, 'Failed to reactivate client.')
      : null

  const closeDeleteModal = () => {
    remove_.reset()
    setShowDeleteModal(false)
    deleteTriggerRef.current?.focus()
  }

  const toggleScope = (scope: string) => {
    const next = selectedScopes.includes(scope)
      ? selectedScopes.filter(s => s !== scope)
      : [...selectedScopes, scope]
    setValue('allowedScopes', next, { shouldDirty: true, shouldValidate: true })
  }

  if (isLoading) {
    return (
      <div role="status" aria-label="Loading client" className="grid grid-cols-1 gap-6 wide:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="flex flex-col gap-6">
          <div className="skeleton h-32" />
          <div className="skeleton h-48" />
        </div>
        <div className="skeleton h-48" />
      </div>
    )
  }

  if (isError || !client) {
    return <p className="text-danger">Client not found or you don't have access.</p>
  }

  return (
    <>
      {showDeleteModal && (
        <DeleteConfirmModal
          clientName={client.clientName}
          onConfirm={() => remove_.mutate()}
          onCancel={closeDeleteModal}
          isPending={remove_.isPending}
          errorMessage={remove_.isError ? apiErrorMessage(remove_.error, 'Failed to delete client.') : null}
        />
      )}

      <div className="flex flex-col gap-6">
        <div>
          <h1 className="title wrap-anywhere">{client.clientName}</h1>
          <p className="mt-1 font-mono text-small wrap-anywhere text-muted">{client.oAuthClientId}</p>
        </div>

        <form onSubmit={handleSubmit(values => update.mutate(values))} noValidate className="flex flex-col gap-6">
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
                <h2 className="heading mb-4">Details</h2>
                <div className="flex flex-col gap-3">
                  <div className="flex justify-between gap-4">
                    <span className="text-muted">Type</span>
                    <span className="font-semibold">{client.clientType}</span>
                  </div>
                  <div className="flex justify-between gap-4">
                    <span className="text-muted">Status</span>
                    <span className={client.isActive ? 'badge-active' : 'badge-inactive'}>
                      {client.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </div>
                  <div className="flex justify-between gap-4">
                    <span className="text-muted">Created</span>
                    <span>{new Date(client.createdAt).toLocaleDateString()}</span>
                  </div>
                </div>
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

          {update.isSuccess && (
            <p className="banner-success">
              Client updated.
            </p>
          )}

          <div className="flex flex-wrap gap-3">
            <button
              type="submit"
              disabled={update.isPending || !isDirty}
              className="btn-primary"
            >
              {update.isPending ? 'Saving…' : 'Save changes'}
            </button>
            <button
              type="button"
              onClick={() => reset()}
              disabled={!isDirty || update.isPending}
              className="btn-quiet"
            >
              Discard
            </button>
          </div>
        </form>

        {/* Danger zone */}
        <div className="panel border-danger-line">
          <h2
            ref={dangerZoneHeadingRef}
            tabIndex={-1}
            className="heading mb-2 text-danger outline-none"
          >
            Danger zone
          </h2>
          {client.isActive ? (
            <>
              <p className="mb-4 text-muted">
                A deactivated client can be reactivated later. Only an inactive client can be deleted
                permanently.
              </p>
              <button
                type="button"
                onClick={() => {
                  reactivate.reset()
                  deactivate.mutate()
                }}
                disabled={isChangingStatus}
                className="btn-danger"
              >
                {deactivate.isPending ? 'Deactivating…' : 'Deactivate client'}
              </button>
            </>
          ) : (
            <>
              <p className="mb-4 text-muted">
                Reactivate this client to use it again, or delete it permanently together with its
                consents and tokens. Deleting cannot be undone.
              </p>
              <div className="flex flex-wrap gap-3">
                <button
                  type="button"
                  onClick={() => {
                    deactivate.reset()
                    reactivate.mutate()
                  }}
                  disabled={isChangingStatus}
                  className="btn-quiet"
                >
                  {reactivate.isPending ? 'Reactivating…' : 'Reactivate client'}
                </button>
                <button
                  ref={deleteTriggerRef}
                  type="button"
                  onClick={() => setShowDeleteModal(true)}
                  disabled={isChangingStatus}
                  className="btn-danger"
                >
                  Delete permanently
                </button>
              </div>
            </>
          )}
          {statusErrorMessage !== null ? (
            <p role="alert" className="banner-danger mt-4">
              {statusErrorMessage}
            </p>
          ) : null}
        </div>
      </div>
    </>
  )
}
