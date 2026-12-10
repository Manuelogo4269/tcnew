<?php

namespace App\Http\Middleware;

use App\Models\Tenant;
use Closure;
use Illuminate\Http\Request;

class InitializeTenancyForTenantAdmin
{
    public function handle(Request $request, Closure $next): mixed
    {
        $tenantParam = session('tenant_admin_tenant_id');

        if (!$tenantParam && $request->routeIs('filament.tenant.auth.login')) {
            $tenantParam = $request->query('tenant');
        }

        \Log::info('tenant-admin-middleware-debug', [
            'sessionId' => session()->getId(),
            'sessionData' => session()->all(),
            'cookie' => $request->cookie('laravel-session'),
        ]);

        if (!$tenantParam) {
            return redirect('/');
        }

        if (function_exists('tenancy') && tenancy()->initialized) {
            return $next($request);
        }

        if ($tenantParam) {
            $tenant = Tenant::where('id', $tenantParam)
                ->orWhereRaw('LOWER(id) = ?', [strtolower($tenantParam)])
                ->first();

            if ($tenant) {
                tenancy()->initialize($tenant);
                session(['tenant_admin_tenant_id' => $tenant->id]);
                return $next($request);
            }
        }

        return redirect('/');
    }
}

