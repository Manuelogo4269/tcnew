<?php

namespace App\Support;

use App\Models\Tenant;

class TenantLookup
{
    public static function find(string $tenantId): ?Tenant
    {
        $tenant = Tenant::where('id', $tenantId)
            ->orWhereRaw('LOWER(id) = ?', [strtolower($tenantId)])
            ->orWhereHas('domains', fn ($query) => $query
                ->where('domain', $tenantId)
                ->orWhere('domain', strtolower($tenantId)))
            ->first();

        if ($tenant) {
            return $tenant;
        }

        $cleanId = strtolower(preg_replace('/[^a-zA-Z0-9]/', '', $tenantId));

        if ($cleanId === '') {
            return null;
        }

        return Tenant::all()->first(fn ($candidate) => strtolower(
            preg_replace('/[^a-zA-Z0-9]/', '', $candidate->id),
        ) === $cleanId);
    }
}
