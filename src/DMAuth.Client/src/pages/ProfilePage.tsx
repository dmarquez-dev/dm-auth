import { useMemo, useRef, useState } from 'react'

import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import { useAuth } from '../auth/useAuth'
import { userApi } from '../api/userApi'

const profileSchema = z.object({
  displayName: z
    .string()
    .min(1, 'Display name is required')
    .max(100, 'Display name must be 100 characters or fewer'),
})

const passwordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Current password is required'),
    newPassword: z.string().min(8, 'New password must be at least 8 characters'),
    confirmPassword: z.string().min(1, 'Please confirm your new password'),
  })
  .refine(values => values.newPassword === values.confirmPassword, {
    message: 'Passwords do not match',
    path: ['confirmPassword'],
  })

// The typed email must equal the account email exactly (no case folding, no trimming).
// It is a client-side guard only: the request carries the current password alone.
const buildDeleteAccountSchema = (accountEmail: string) =>
  z
    .object({
      currentPassword: z.string().min(1, 'Current password is required'),
      confirmEmail: z.string(),
    })
    .refine(values => values.confirmEmail === accountEmail, {
      message: 'Type your email exactly as shown to confirm',
      path: ['confirmEmail'],
    })

type ProfileFormValues = z.infer<typeof profileSchema>
type PasswordFormValues = z.infer<typeof passwordSchema>
type DeleteAccountFormValues = z.infer<ReturnType<typeof buildDeleteAccountSchema>>

const DELETE_ACCOUNT_FALLBACK_ERROR = 'Failed to delete your account.'

function Field({
  label,
  value,
}: {
  label: string
  value: string
}) {
  return (
    <div>
      <p className="text-small font-semibold text-muted">{label}</p>
      <p className="mt-0.5 wrap-anywhere">{value}</p>
    </div>
  )
}

function DeleteAccountForm({
  accountEmail,
  onCancel,
}: {
  accountEmail: string
  onCancel: () => void
}) {
  const queryClient = useQueryClient()
  const schema = useMemo(() => buildDeleteAccountSchema(accountEmail), [accountEmail])

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm<DeleteAccountFormValues>({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: '', confirmEmail: '' },
  })

  const [currentPassword, confirmEmail] = useWatch({
    control,
    name: ['currentPassword', 'confirmEmail'],
  })

  const deleteAccount = useMutation({
    mutationFn: (values: DeleteAccountFormValues) =>
      userApi.deleteAccount({ currentPassword: values.currentPassword }),
    onSuccess: () => {
      queryClient.clear()
      window.location.href = '/login'
    },
    onError: (error) => {
      const message = isAxiosError(error)
        ? (error.response?.data?.message ?? DELETE_ACCOUNT_FALLBACK_ERROR)
        : DELETE_ACCOUNT_FALLBACK_ERROR
      setError('root', { message })
    },
  })

  const isBusy = isSubmitting || deleteAccount.isPending
  const canSubmit = confirmEmail === accountEmail && currentPassword !== '' && !isBusy

  return (
    <form
      onSubmit={handleSubmit(values => deleteAccount.mutate(values))}
      noValidate
      className="mt-4 flex flex-col gap-4"
    >
      <p className="text-muted">
        To confirm, enter your current password and type <span className="font-semibold wrap-anywhere text-ink">{accountEmail}</span>.
      </p>

      <div>
        <label htmlFor="deleteCurrentPassword" className="field-label">
          Current password
        </label>
        <input
          {...register('currentPassword')}
          id="deleteCurrentPassword"
          type="password"
          autoComplete="current-password"
          autoFocus
          className="field"
        />
        {errors.currentPassword && (
          <p className="field-error">{errors.currentPassword.message}</p>
        )}
      </div>

      <div>
        <label htmlFor="deleteConfirmEmail" className="field-label">
          Type your email to confirm
        </label>
        <input
          {...register('confirmEmail')}
          id="deleteConfirmEmail"
          type="text"
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          className="field"
        />
        {errors.confirmEmail && (
          <p className="field-error">{errors.confirmEmail.message}</p>
        )}
      </div>

      {errors.root && (
        <p role="alert" className="banner-danger">
          {errors.root.message}
        </p>
      )}

      <div className="flex flex-wrap gap-3">
        <button
          type="submit"
          disabled={!canSubmit}
          className="btn-danger"
        >
          Delete my account
        </button>
        <button
          type="button"
          onClick={onCancel}
          disabled={isBusy}
          className="btn-quiet"
        >
          Cancel
        </button>
      </div>
    </form>
  )
}

function DangerZone({ accountEmail }: { accountEmail: string }) {
  const [isFormOpen, setIsFormOpen] = useState(false)
  const triggerRef = useRef<HTMLButtonElement>(null)

  const closeForm = () => {
    setIsFormOpen(false)
    triggerRef.current?.focus()
  }

  return (
    <section aria-labelledby="dangerZoneHeading" className="panel border-danger-line">
      <h2 id="dangerZoneHeading" className="heading mb-2 text-danger">
        Danger zone
      </h2>
      <p className="mb-4 text-muted">
        Deleting your account permanently removes it together with every client you own and their
        consents and tokens. It cannot be undone.
      </p>
      <button
        ref={triggerRef}
        type="button"
        aria-expanded={isFormOpen}
        onClick={() => setIsFormOpen(current => !current)}
        className="btn-danger"
      >
        Delete account
      </button>
      {isFormOpen ? <DeleteAccountForm accountEmail={accountEmail} onCancel={closeForm} /> : null}
    </section>
  )
}

export function ProfilePage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()

  const profileForm = useForm<ProfileFormValues>({
    resolver: zodResolver(profileSchema),
    values: { displayName: user?.displayName ?? '' },
  })

  const passwordForm = useForm<PasswordFormValues>({
    resolver: zodResolver(passwordSchema),
  })

  const updateProfile = useMutation({
    mutationFn: (values: ProfileFormValues) => userApi.updateProfile(values),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['auth', 'me'] })
      profileForm.reset(profileForm.getValues())
    },
    onError: (error) => {
      const message = isAxiosError(error)
        ? (error.response?.data?.message ?? 'Failed to update profile.')
        : 'Something went wrong.'
      profileForm.setError('root', { message })
    },
  })

  const changePassword = useMutation({
    mutationFn: (values: PasswordFormValues) =>
      userApi.changePassword({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
      }),
    onSuccess: () => {
      passwordForm.reset()
    },
    onError: (error) => {
      if (isAxiosError(error) && error.response?.status === 401) {
        passwordForm.setError('currentPassword', { message: 'Incorrect password.' })
        return
      }
      passwordForm.setError('root', { message: 'Failed to change password. Please try again.' })
    },
  })

  return (
    <div className="flex flex-col gap-6">
      <h1 className="title">Profile</h1>

      <div className="grid grid-cols-1 gap-6 wide:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="flex flex-col gap-6">
          <section className="panel">
            <h2 className="heading mb-3">
              <label htmlFor="displayName">Display name</label>
            </h2>
            <form
              onSubmit={profileForm.handleSubmit(values => updateProfile.mutate(values))}
              noValidate
              className="flex flex-col gap-4"
            >
              <div>
                <input
                  {...profileForm.register('displayName')}
                  id="displayName"
                  type="text"
                  autoComplete="name"
                  className="field"
                />
                {profileForm.formState.errors.displayName && (
                  <p className="field-error">
                    {profileForm.formState.errors.displayName.message}
                  </p>
                )}
              </div>

              {profileForm.formState.errors.root && (
                <p role="alert" className="banner-danger">
                  {profileForm.formState.errors.root.message}
                </p>
              )}

              {updateProfile.isSuccess && (
                <p className="banner-success">
                  Display name updated.
                </p>
              )}

              <div>
                <button
                  type="submit"
                  disabled={updateProfile.isPending || !profileForm.formState.isDirty}
                  className="btn-primary"
                >
                  {updateProfile.isPending ? 'Saving…' : 'Save'}
                </button>
              </div>
            </form>
          </section>

          <section className="panel">
            <h2 className="heading mb-4">Change password</h2>
            <form
              onSubmit={passwordForm.handleSubmit(values => changePassword.mutate(values))}
              noValidate
              className="flex flex-col gap-4"
            >
              <div>
                <label htmlFor="currentPassword" className="field-label">
                  Current password
                </label>
                <input
                  {...passwordForm.register('currentPassword')}
                  id="currentPassword"
                  type="password"
                  autoComplete="current-password"
                  className="field"
                />
                {passwordForm.formState.errors.currentPassword && (
                  <p className="field-error">
                    {passwordForm.formState.errors.currentPassword.message}
                  </p>
                )}
              </div>

              <div>
                <label htmlFor="newPassword" className="field-label">
                  New password
                </label>
                <input
                  {...passwordForm.register('newPassword')}
                  id="newPassword"
                  type="password"
                  autoComplete="new-password"
                  className="field"
                />
                {passwordForm.formState.errors.newPassword && (
                  <p className="field-error">
                    {passwordForm.formState.errors.newPassword.message}
                  </p>
                )}
              </div>

              <div>
                <label htmlFor="confirmPassword" className="field-label">
                  Confirm new password
                </label>
                <input
                  {...passwordForm.register('confirmPassword')}
                  id="confirmPassword"
                  type="password"
                  autoComplete="new-password"
                  className="field"
                />
                {passwordForm.formState.errors.confirmPassword && (
                  <p className="field-error">
                    {passwordForm.formState.errors.confirmPassword.message}
                  </p>
                )}
              </div>

              {passwordForm.formState.errors.root && (
                <p role="alert" className="banner-danger">
                  {passwordForm.formState.errors.root.message}
                </p>
              )}

              {changePassword.isSuccess && (
                <p className="banner-success">
                  Password changed successfully.
                </p>
              )}

              <div>
                <button
                  type="submit"
                  disabled={changePassword.isPending}
                  className="btn-primary"
                >
                  {changePassword.isPending ? 'Changing…' : 'Change password'}
                </button>
              </div>
            </form>
          </section>
        </div>

        <div className="flex flex-col gap-6">
          <section className="panel">
            <h2 className="heading mb-4">Account</h2>
            <div className="flex flex-col gap-4">
              <Field label="Username" value={user?.username ?? '—'} />
              <Field label="Email" value={user?.email ?? '—'} />
              <div>
                <p className="text-small font-semibold text-muted">Email verified</p>
                <span className={`mt-0.5 ${user?.emailVerified ? 'badge-active' : 'badge-inactive'}`}>
                  {user?.emailVerified ? 'Verified' : 'Not verified'}
                </span>
              </div>
            </div>
          </section>
        </div>
      </div>

      {user !== null ? <DangerZone accountEmail={user.email} /> : null}
    </div>
  )
}
