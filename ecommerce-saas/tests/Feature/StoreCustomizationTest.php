<?php

namespace Tests\Feature;

use App\Models\StoreSetting;
use App\Models\Tenant;
use Tests\TestCase;

class StoreCustomizationTest extends TestCase
{
    public function test_tenant_design_customization_renders_on_storefront_and_api(): void
    {
        $tenant = Tenant::findOrFail('conceptos7');

        // Backup current settings
        $originalSettings = $tenant->run(fn () => StoreSetting::first()?->toArray());

        // 1. Customize design, colors, font, and WhatsApp in tenant DB
        $tenant->run(function () {
            StoreSetting::updateOrCreate(
                ['id' => 1],
                [
                    'store_name' => 'D & R CONCEPTOS Vanguardia',
                    'tagline' => 'Diseño Exclusivo y Boutique',
                    'primary_color' => '#2563eb',
                    'secondary_color' => '#f8fafc',
                    'font_family' => 'Inter',
                    'banner_url' => 'https://images.unsplash.com/test-banner.jpg',
                    'hero_title' => 'Colección Futura 2026',
                    'hero_subtitle' => 'Descubre las tendencias que definen el estilo moderno.',
                    'hero_button_text' => 'Comprar Ahora',
                    'show_announcement' => true,
                    'announcement_text' => '¡Envío express gratis por tiempo limitado!',
                    'whatsapp_number' => '+52 55 9876 5432',
                    'instagram_url' => 'https://instagram.com/conceptos.7',
                ]
            );
        });

        // 2. Verify Storefront (HTML) dynamically displays these colors and fonts
        $response = $this->get('http://localhost/conceptos7/');
        $response->assertStatus(200);
        $response->assertSee('D & R CONCEPTOS Vanguardia');
        $response->assertSee('Diseño Exclusivo y Boutique');
        $response->assertSee('--accent: #2563eb;', false);
        $response->assertSee('--paper: #f8fafc;', false);
        $response->assertSee("'Inter', sans-serif", false);
        $response->assertSee('Colección Futura 2026');
        $response->assertSee('Comprar Ahora');
        $response->assertSee('¡Envío express gratis por tiempo limitado!');
        $response->assertSee('wa.me/525598765432', false);
        $response->assertSee('instagram.com/conceptos.7', false);

        // 3. Verify Mobile API settings endpoint returns full design tokens
        $apiResponse = $this->getJson('/api/stores/conceptos7/settings');
        $apiResponse->assertStatus(200)
            ->assertJson([
                'store_name' => 'D & R CONCEPTOS Vanguardia',
                'tagline' => 'Diseño Exclusivo y Boutique',
                'primary_color' => '#2563eb',
                'secondary_color' => '#f8fafc',
                'font_family' => 'Inter',
                'hero_title' => 'Colección Futura 2026',
                'whatsapp_number' => '+52 55 9876 5432',
            ]);

        // 4. Verify Tenant Admin Panel (/tenant-admin) dynamically adopts the tenant brand color (#2563eb)
        $adminUser = $tenant->run(fn () => \App\Models\TenantUser::where('email', 'admin@conceptos7.com')->first());
        $adminResponse = $this->withSession(['tenant_admin_tenant_id' => 'conceptos7'])
            ->actingAs($adminUser, 'tenant')
            ->get('http://localhost/tenant-admin?tenant=conceptos7');
        $adminResponse->assertStatus(200);
        $adminResponse->assertSee('--tenant-brand-primary: #2563eb;', false);

        // Restore original settings
        if ($originalSettings) {
            $tenant->run(fn () => StoreSetting::updateOrCreate(['id' => 1], $originalSettings));
        }
    }

    public function test_storefront_renders_categories_filter_product_modal_and_official_business_links(): void
    {
        $tenant = Tenant::findOrFail('conceptos7');

        $tenant->run(function () {
            StoreSetting::updateOrCreate(
                ['id' => 1],
                [
                    'official_website_url' => 'https://www.conceptos7.com.mx',
                ]
            );
        });

        $response = $this->get('http://localhost/conceptos7/');
        $response->assertStatus(200);

        // 1. Verify Business Redirect Buttons & Links (Official website is omitted for customers)
        $response->assertDontSee('Sitio Web ↗');
        $response->assertDontSee('https://www.conceptos7.com.mx', false);
        $response->assertSee('Inicio de la Tienda');
        $response->assertSee('Navegación de la Tienda');
        $response->assertSee('/conceptos7', false);

        // 2. Verify Category Carousel & Interactive Filter Pills
        $response->assertSee('Explorar por Categoría');
        $response->assertSee('id="categoryPills"', false);
        $response->assertSee('cat-pill', false);
        $response->assertSee('selectCategory', false);
        $response->assertSee('active-cat', false);

        // 3. Verify Enriched Product Detail Modal & Actions
        $response->assertSee('id="productDetailModal"', false);
        $response->assertSee('id="modalSku"', false);
        $response->assertSee('id="modalStock"', false);
        $response->assertSee('id="modalQtyDisplay"', false);
        $response->assertSee('id="modalSubtotal"', false);
        $response->assertSee('specs-grid', false);
        $response->assertSee('btn-whatsapp-order', false);
        $response->assertSee('id="modalRelatedGrid"', false);
        $response->assertSee('copyProductDirectLink', false);
    }

    public function test_standalone_company_page_is_accessible_directly_without_entering_app(): void
    {
        // 1. Direct vanity URL /{tenant} (e.g. /conceptos7) operates as an independent web page
        $directResponse = $this->get('/conceptos7');
        $directResponse->assertStatus(200);
        $directResponse->assertSee('btn-share-store', false);
        $directResponse->assertSee('copyStoreUrl', false);
        $directResponse->assertSee('href="#inicio"', false);
        
        $directResponse->assertSee('Página web oficial', false);

        // 2. Standard path /tienda/{tenant} also routes seamlessly
        $tiendaResponse = $this->get('/tienda/conceptos7');
        $tiendaResponse->assertStatus(301);
        $tiendaResponse = $this->get('/conceptos7');
        $tiendaResponse->assertStatus(200);
        $tiendaResponse->assertSee('btn-share-store', false);
        $tiendaResponse->assertSee('copyStoreUrl', false);

        // 3. Verify Admin Settings displays the independent website link
        $tenant = Tenant::findOrFail('conceptos7');
        $adminUser = $tenant->run(fn () => \App\Models\TenantUser::where('email', 'admin@conceptos7.com')->first());
        $adminResponse = $this->withSession(['tenant_admin_tenant_id' => 'conceptos7'])
            ->actingAs($adminUser, 'tenant')
            ->get('http://localhost/tenant-admin/store-settings/1/edit?tenant=conceptos7');
        $adminResponse->assertStatus(200);
        $adminResponse->assertSee('Página Web Oficial e Independiente de tu Empresa');
        $adminResponse->assertSee('/conceptos7', false);
    }
}


