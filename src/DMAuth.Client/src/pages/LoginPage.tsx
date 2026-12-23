import { Link, useNavigate, useSearchParams } from 'react-router-dom'

import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'

import { authApi } from '../api/authApi'
import { apiUrl, isApiAuthorizeUrl, isAppRelativePath } from '../api/client'
import { useSignInConnection } from '../components/useSignInConnection'

const schema = z.object({
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: z.string().min(1, 'Password is required'),
})

type FormValues = z.infer<typeof schema>

const DEFAULT_RETURN_URL = '/dashboard'

// The router takes any app-relative path except one under /connect/: those belong to the API.
const isRouterPath = (url: string) =>
  isAppRelativePath(url) &&
  !new URL(url, window.location.origin).pathname.startsWith('/connect/')

export function LoginPage() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const { isConnected, connect } = useSignInConnection()
  const [searchParams] = useSearchParams()
  const returnUrl = searchParams.get('returnUrl') ?? DEFAULT_RETURN_URL

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({ resolver: zodResolver(schema) })

  const onSubmit = async (values: FormValues) => {
    try {
      await authApi.login(values)
      const refetched = queryClient.invalidateQueries({ queryKey: ['auth', 'me'] })
      if (!(await connect(refetched))) return
      if (isApiAuthorizeUrl(returnUrl)) {
        // Resume an OAuth authorization on the API; the router cannot reach it.
        window.location.assign(isAppRelativePath(returnUrl) ? apiUrl(returnUrl) : returnUrl)
      } else {
        navigate(isRouterPath(returnUrl) ? returnUrl : DEFAULT_RETURN_URL, { replace: true })
      }
    } catch (error) {
      const message =
        isAxiosError(error) && error.response?.status === 401
          ? 'Incorrect email or password.'
          : 'Something went wrong. Please try again.'
      setError('root', { message })
    }
  }

  // After window.location.assign the submit is over, but the page is still leaving.
  const isSigningIn = isSubmitting || isConnected
  const justRegistered = searchParams.get('registered') === '1'

  return (
    <>
      <h1 className="title mb-6">Sign in</h1>

      {justRegistered && (
        <p className="banner-success mb-4">
          Account created — sign in to continue.
        </p>
      )}

      <form onSubmit={handleSubmit(onSubmit)} noValidate className="flex flex-col gap-4">
        <div>
          <label htmlFor="email" className="field-label">
            Email
          </label>
          <input
            {...register('email')}
            id="email"
            type="email"
            autoComplete="email"
            className="field"
          />
          {errors.email && (
            <p className="field-error">{errors.email.message}</p>
          )}
        </div>

        <div>
          <label htmlFor="password" className="field-label">
            Password
          </label>
          <input
            {...register('password')}
            id="password"
            type="password"
            autoComplete="current-password"
            className="field"
          />
          {errors.password && (
            <p className="field-error">{errors.password.message}</p>
          )}
        </div>

        {errors.root && (
          <p role="alert" className="banner-danger">
            {errors.root.message}
          </p>
        )}

        <button
          type="submit"
          disabled={isSigningIn}
          className="btn-primary mt-1 w-full"
        >
          {isSigningIn ? 'Signing in…' : 'Sign in'}
        </button>
      </form>

      <p className="mt-6 text-center text-muted">
        Don't have an account?{' '}
        <Link to="/register" className="link">
          Create one
        </Link>
      </p>
    </>
  )
}
