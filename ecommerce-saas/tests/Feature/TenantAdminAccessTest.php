<?php

namespace Tests\Feature;

use App\Models\Tenant;
use Illuminate\Support\Facades\Route;
use Tests\TestCase;

class TenantAdminAccessTest extends TestCase
{
    public function test_direct_subdomain_tenant_admin_is_blocked(): void
    {
        $response = $this->get('http://conceptos7.localhost/tenant-admin');
        $response->assertRedirect('/');
    }

    public function test_direct_tenant_admin_urls_are_blocked_without_entry_route(): void
    {
        $adminUrls = collect(Route::getRoutes()->getRoutes())
            ->filter(fn ($route) => str_starts_with($route->uri(), 'tenant-admin'))
            ->filter(fn ($route) => in_array('GET', $route->methods(), true))
            ->map(fn ($route) => '/' . preg_replace('/\{[^}]+\}/', '1', $route->uri()))
            ->unique()
            ->values();

        $this->assertNotEmpty($adminUrls);

        foreach ($adminUrls as $url) {
            $response = $this->get($url);
            $response->assertRedirect('/');
        }

        $this->get('/tenant-admin?tenant=conceptos7')->assertRedirect('/');
        $this->get('/tenant-admin/login?tenant=conceptos7')->assertOk();
    }

    public function test_all_universal_path_tenant_admin_routes_redirect_without_auto_login(): void
    {
        $tenantIds = Tenant::where('id', 'not like', 'test%')->pluck('id');

        $this->assertNotEmpty($tenantIds);

        foreach ($tenantIds as $tenantId) {
            $response = $this->get("/tienda/{$tenantId}/admin");
            $response->assertStatus(302);
            $response->assertRedirect("/tenant-admin/login?tenant={$tenantId}");
            $response->assertSessionHas('tenant_admin_tenant_id', $tenantId);
            $this->assertFalse(auth()->guard('tenant')->check());
        }
    }

    public function test_entry_route_allows_the_selected_tenant_login_page(): void
    {
        $entryResponse = $this->get('/tienda/conceptos7/admin');

        $entryResponse->assertRedirect('/tenant-admin/login?tenant=conceptos7');
        $entryResponse->assertSessionHas('tenant_admin_tenant_id', 'conceptos7');

        $loginResponse = $this->withSession(['tenant_admin_tenant_id' => 'conceptos7'])
            ->get('/tenant-admin/login');

        $loginResponse->assertOk();
    }

    public function test_entry_route_forces_an_existing_tenant_session_to_log_in_again(): void
    {
        $tenant = Tenant::findOrFail('conceptos7');
        $adminUser = $tenant->run(fn () => \App\Models\TenantUser::where('email', 'admin@conceptos7.com')->first());

        $response = $this->actingAs($adminUser, 'tenant')
            ->get('/tienda/conceptos7/admin');

        $response->assertRedirect('/tenant-admin/login?tenant=conceptos7');
        $this->assertFalse(auth()->guard('tenant')->check());
    }

    public function test_livewire_tenant_referer_pattern_is_valid(): void
    {
        $referer = 'https://atelier-zacatecas.onrender.com/tenant-admin/login?tenant=conceptos7';

        $this->assertSame(
            1,
            preg_match('~https?://[^/]+/([^/?#]+)~', $referer, $matches),
        );
        $this->assertSame('tenant-admin', $matches[1]);
    }

    public function test_tenant_admin_panel_accessible_with_session(): void
    {
        $tenant = Tenant::findOrFail('conceptos7');
        $adminUser = $tenant->run(fn () => \App\Models\TenantUser::where('email', 'admin@conceptos7.com')->first());

        $response = $this->withSession(['tenant_admin_tenant_id' => 'conceptos7'])
            ->actingAs($adminUser, 'tenant')
            ->get('/tenant-admin');

        $response->assertStatus(200);
        $response->assertSee('Atelier');
    }
}

