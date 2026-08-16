namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Los tests de integración comparten una sola instancia de la API y del schema de tests.
/// Van en serie a propósito: cada uno limpia los datos de usuario al empezar, y correrlos
/// en paralelo contra la misma base los haría interferir entre sí.
/// </summary>
[CollectionDefinition(nameof(ColeccionDeApi), DisableParallelization = true)]
public class ColeccionDeApi : ICollectionFixture<ApiFactory>;
