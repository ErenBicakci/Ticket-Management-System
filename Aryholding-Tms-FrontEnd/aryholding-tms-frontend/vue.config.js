const { defineConfig } = require('@vue/cli-service')
module.exports = defineConfig({
  transpileDependencies: true,
  devServer: {
    proxy: {
      '/api': {
        target: 'http://localhost:9080',
        changeOrigin: true,
        secure: false,
        logLevel: 'debug',
        onProxyReq: (proxyReq) => {
          console.log('Proxying request to:', proxyReq.getHeader('host') + proxyReq.path);
        },
        onProxyRes: (proxyRes) => {
          console.log('Proxy response status:', proxyRes.statusCode);
        }
      }
    }
  }
})
