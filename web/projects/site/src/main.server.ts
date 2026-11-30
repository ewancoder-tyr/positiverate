import { BootstrapContext, bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { serverConfig } from './app/app.config.server';

// Used only by the build, which renders the pages to static files (angular.json: "outputMode": "static").
// Nothing of this runs on the server that hosts the site.
const bootstrap = (context: BootstrapContext) => bootstrapApplication(App, serverConfig, context);

export default bootstrap;
