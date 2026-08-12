window.AdminCharts = (function () {
    'use strict';
    const charts = {};

    const colors = {
        yellow: '#ffbc0d',
        red: '#da291c',
        blue: '#3b82f6',
        green: '#16a34a',
        purple: '#7c3aed',
        teal: '#0d9488',
        slate: '#64748b',
        amber: '#f59e0b'
    };

    function destroy(id) {
        if (charts[id]) {
            charts[id].destroy();
            delete charts[id];
        }
    }

    function canvas(id) {
        return document.getElementById(id);
    }

    function lineChart(id, labels, values, label, color) {
        const el = canvas(id);
        if (!el || !window.Chart) return;
        destroy(id);
        charts[id] = new Chart(el, {
            type: 'line',
            data: {
                labels: labels,
                datasets: [{
                    label: label,
                    data: values,
                    borderColor: color || colors.blue,
                    backgroundColor: 'rgba(59,130,246,0.12)',
                    fill: true,
                    tension: 0.3,
                    pointRadius: 3
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: { y: { beginAtZero: true } }
            }
        });
    }

    function barChart(id, labels, values, color) {
        const el = canvas(id);
        if (!el || !window.Chart) return;
        destroy(id);
        charts[id] = new Chart(el, {
            type: 'bar',
            data: {
                labels: labels,
                datasets: [{
                    data: values,
                    backgroundColor: color || colors.yellow,
                    borderRadius: 4
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: { y: { beginAtZero: true } }
            }
        });
    }

    function doughnutChart(id, labels, values, palette) {
        const el = canvas(id);
        if (!el || !window.Chart) return;
        destroy(id);
        const paletteColors = palette || [colors.amber, colors.blue, colors.red, colors.green, colors.teal, colors.purple, colors.slate];
        charts[id] = new Chart(el, {
            type: 'doughnut',
            data: {
                labels: labels,
                datasets: [{
                    data: values,
                    backgroundColor: labels.map((_, i) => paletteColors[i % paletteColors.length])
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: 'bottom' } }
            }
        });
    }

    function dualLine(id, labels, net, gst) {
        const el = canvas(id);
        if (!el || !window.Chart) return;
        destroy(id);
        charts[id] = new Chart(el, {
            type: 'line',
            data: {
                labels: labels,
                datasets: [
                    {
                        label: 'Net Sales',
                        data: net,
                        borderColor: colors.green,
                        backgroundColor: 'rgba(22,163,74,0.1)',
                        fill: true,
                        tension: 0.3
                    },
                    {
                        label: 'GST',
                        data: gst,
                        borderColor: colors.purple,
                        backgroundColor: 'rgba(124,58,237,0.08)',
                        fill: true,
                        tension: 0.3
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: 'bottom' } },
                scales: { y: { beginAtZero: true } }
            }
        });
    }

    function renderDashboard(data) {
        if (!data) return;
        const pts = (arr) => ({
            labels: (arr || []).map(x => x.label ?? x.Label ?? ''),
            values: (arr || []).map(x => Number(x.value ?? x.Value ?? 0))
        });

        const daily = pts(data.daily_sales || data.dailySales);
        lineChart('chart-daily-sales', daily.labels, daily.values, 'Sales', colors.blue);

        const monthly = pts(data.monthly_sales || data.monthlySales);
        lineChart('chart-monthly-sales', monthly.labels, monthly.values, 'Sales', colors.teal);

        const status = pts(data.orders_by_status || data.ordersByStatus);
        doughnutChart('chart-orders-status', status.labels, status.values);

        const top = pts(data.top_products || data.topProducts);
        barChart('chart-top-products', top.labels, top.values, colors.yellow);

        const cats = pts(data.category_sales || data.categorySales);
        barChart('chart-category-sales', cats.labels, cats.values, colors.red);

        const types = pts(data.order_type_sales || data.orderTypeSales);
        doughnutChart('chart-order-type', types.labels, types.values, [colors.blue, colors.amber]);

        const pay = pts(data.payment_sales || data.paymentSales);
        doughnutChart('chart-payment', pay.labels, pay.values, [colors.green, colors.slate]);

        const rev = data.revenue_vs_gst || data.revenueVsGst || [];
        dualLine(
            'chart-revenue-gst',
            rev.map(x => x.label ?? x.Label ?? ''),
            rev.map(x => Number(x.net ?? x.Net ?? 0)),
            rev.map(x => Number(x.gst ?? x.Gst ?? 0))
        );

        const hourly = pts(data.hourly_orders || data.hourlyOrders);
        barChart('chart-hourly', hourly.labels, hourly.values, colors.purple);
    }

    function destroyAll() {
        Object.keys(charts).forEach(destroy);
    }

    return { renderDashboard, destroyAll };
})();
