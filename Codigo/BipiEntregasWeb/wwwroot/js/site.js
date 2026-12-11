
/* ============================================
            MAPA DE ENDEREÇOS
   ============================================ */

document.addEventListener("DOMContentLoaded", function () {

    const modal = document.getElementById("modalMapaEndereco");

    if (!modal) return;

    const mensagem = document.getElementById("mensagemMapa");
    const botaoConfirmar = document.getElementById("confirmarLocalizacao");
    const botaoGPS = document.getElementById("usarLocalizacaoAtual");

    let mapa = null;
    let marcador = null;
    let coordenadasSelecionadas = null;
    let tipoEndereco = "Origem";

    function selecionarLocalizacao(latitude, longitude) {

        coordenadasSelecionadas = {
            lat: latitude,
            lng: longitude
        };

        if (!marcador) {
            marcador = L.marker([latitude, longitude]).addTo(mapa);
        } else {
            marcador.setLatLng([latitude, longitude]);
        }

        mapa.setView([latitude, longitude], 17);

        // Libera o botão de confirmação.
        botaoConfirmar.disabled = false;

        mensagem.textContent =
            "Localização selecionada. Clique em Confirmar endereço.";
    }

    // Identifica se estamos selecionando origem ou destino.
    modal.addEventListener("show.bs.modal", function (evento) {

        tipoEndereco =
            evento.relatedTarget?.id === "abrirMapaDestino"
                ? "Destino"
                : "Origem";

        coordenadasSelecionadas = null;
        botaoConfirmar.disabled = true;

        document.getElementById("tituloMapaEndereco").textContent =
            tipoEndereco === "Origem"
                ? "Selecionar local de coleta"
                : "Selecionar local de destino";

        mensagem.textContent = "Selecione um ponto no mapa.";

        if (mapa && marcador) {
            mapa.removeLayer(marcador);
            marcador = null;
        }
    });

    modal.addEventListener("shown.bs.modal", function () {

        if (typeof L === "undefined") {
            mensagem.textContent = "Biblioteca Leaflet não encontrada.";
            return;
        }

        if (!mapa) {

            mapa = L.map("mapaEndereco").setView(
                [-14.235, -51.925],
                4
            );

            L.tileLayer(
                "https://tile.openstreetmap.org/{z}/{x}/{y}.png",
                {
                    maxZoom: 19,
                    attribution: "&copy; OpenStreetMap contributors"
                }
            ).addTo(mapa);

            mapa.on("click", function (evento) {
                selecionarLocalizacao(
                    evento.latlng.lat,
                    evento.latlng.lng
                );
            });
        }

        mapa.invalidateSize();
    });

    // Localização atual do dispositivo.
    botaoGPS.addEventListener("click", function () {

        if (!navigator.geolocation) {
            mensagem.textContent =
                "Este navegador não oferece geolocalização.";
            return;
        }

        mensagem.textContent = "Obtendo localização...";

        navigator.geolocation.getCurrentPosition(
            function (posicao) {
                selecionarLocalizacao(
                    posicao.coords.latitude,
                    posicao.coords.longitude
                );
            },
            function () {
                mensagem.textContent =
                    "Não foi possível obter sua localização. " +
                    "Selecione um ponto no mapa.";
            },
            {
                enableHighAccuracy: true,
                timeout: 12000,
                maximumAge: 30000
            }
        );
    });

    function preencherCampo(nome, valor) {

        const campo = document.getElementById(nome);

        if (!campo) return;

        campo.value = valor || "";

        campo.dispatchEvent(
            new Event("input", { bubbles: true })
        );

        campo.dispatchEvent(
            new Event("change", { bubbles: true })
        );
    }

    // Confirma o ponto selecionado e procura seu endereço.
    botaoConfirmar.addEventListener("click", async function () {

        if (!coordenadasSelecionadas) return;

        const coordenadas = { ...coordenadasSelecionadas };
        const tipo = tipoEndereco;

        botaoConfirmar.disabled = true;
        mensagem.textContent = "Consultando endereço selecionado...";

        try {

            const parametros = new URLSearchParams({
                format: "jsonv2",
                lat: String(coordenadas.lat),
                lon: String(coordenadas.lng),
                zoom: "18",
                addressdetails: "1",
                "accept-language": "pt-BR"
            });

            const resposta = await fetch(
                "https://nominatim.openstreetmap.org/reverse?" +
                parametros.toString(),
                {
                    headers: {
                        Accept: "application/json"
                    }
                }
            );

            if (!resposta.ok) {
                throw new Error("Falha na consulta do endereço.");
            }

            const dados = await resposta.json();

            if (dados.error || !dados.address) {
                throw new Error("Endereço não encontrado.");
            }

            const endereco = dados.address;

            const rua =
                endereco.road ||
                endereco.pedestrian ||
                endereco.residential ||
                endereco.footway ||
                "";

            const numero = endereco.house_number || "";

            const cidade =
                endereco.city ||
                endereco.town ||
                endereco.village ||
                endereco.municipality ||
                "";

            const cep = (endereco.postcode || "")
                .replace(/\D/g, "")
                .slice(0, 8);

            const bairro =
                endereco.suburb ||
                endereco.neighbourhood ||
                endereco.quarter ||
                endereco.city_district ||
                "";

            preencherCampo("Rua" + tipo, rua);
            preencherCampo("Numero" + tipo, numero);
            preencherCampo("Cidade" + tipo, cidade);
            preencherCampo("Cep" + tipo, cep);
            preencherCampo("Bairro" + tipo, bairro);

            // Se o bairro não for identificado,
            // o usuário poderá preenchê-lo manualmente.
            const campoBairro = document.getElementById(
                "campoBairro" + tipo
            );

            if (campoBairro) {
                campoBairro.hidden = Boolean(bairro);
            }

            // Informa quais campos ainda precisam ser preenchidos.
            const faltantes = [];

            if (!rua) faltantes.push("rua");
            if (!numero) faltantes.push("número");
            if (!cidade) faltantes.push("cidade");
            if (!cep) faltantes.push("CEP");
            if (!bairro) faltantes.push("bairro");

            const botaoMapa = document.getElementById(
                tipo === "Origem"
                    ? "abrirMapaOrigem"
                    : "abrirMapaDestino"
            );

            if (botaoMapa) {

                let aviso = document.getElementById(
                    "avisoMapa" + tipo
                );

                if (!aviso) {
                    aviso = document.createElement("p");
                    aviso.id = "avisoMapa" + tipo;
                    aviso.className = "small mt-2";
                    aviso.setAttribute("role", "status");
                    botaoMapa.insertAdjacentElement(
                        "afterend", aviso
                    );
                }

                aviso.textContent = faltantes.length
                    ? "Confira o endereço e complete: " +
                    faltantes.join(", ") + "."
                    : "Endereço preenchido. Confira os dados.";
            }

            // Fecha o modal somente depois de preencher.
            bootstrap.Modal.getInstance(modal)?.hide();

        } catch (erro) {

            mensagem.textContent =
                "Não foi possível consultar o endereço. " +
                "Você pode tentar novamente ou preencher manualmente.";

            console.error("Erro na consulta do endereço:", erro);

        } finally {

            botaoConfirmar.disabled =
                coordenadasSelecionadas === null;
        }
    });

});


/* ==========================================
   NAVEGAÇÃO - ENDEREÇOS E EMBALAGEM
   ========================================== */

document.addEventListener("DOMContentLoaded", function () {

    const etapaEnderecos =
        document.getElementById("etapaEnderecos");

    const etapaEmbalagem =
        document.getElementById("etapaEmbalagem");

    const proximo =
        document.getElementById("proximoEmbalagem");

    const voltar =
        document.getElementById("voltarEnderecos");

    const indicadorEnderecos =
        document.getElementById("indicadorEnderecos");

    const indicadorEmbalagem =
        document.getElementById("indicadorEmbalagem");

    const subtitulo =
        document.getElementById("subtituloEnvio");

    if (!etapaEnderecos ||
        !etapaEmbalagem ||
        !proximo ||
        !voltar) {
        return;
    }

    // Limpa mensagens de validação quando o usuário corrige.
    etapaEnderecos.addEventListener("input", function (evento) {
        if (evento.target.setCustomValidity) {
            evento.target.setCustomValidity("");
        }
    });

    proximo.addEventListener("click", function () {

        // O bairro é obrigatório no modelo atual.
        // Se o mapa não o encontrou, solicita ao usuário.
        for (const tipo of ["Origem", "Destino"]) {

            const bairro =
                document.getElementById("Bairro" + tipo);

            const grupo =
                document.getElementById("campoBairro" + tipo);

            if (bairro && grupo && !bairro.value.trim()) {
                grupo.hidden = false;
            }
        }

        const camposObrigatorios = [
            "RuaOrigem",
            "NumeroOrigem",
            "CidadeOrigem",
            "CepOrigem",
            "BairroOrigem",
            "RuaDestino",
            "NumeroDestino",
            "CidadeDestino",
            "CepDestino",
            "BairroDestino"
        ];

        for (const nome of camposObrigatorios) {

            const campo = document.getElementById(nome);

            if (!campo) {
                console.error("Campo não encontrado:", nome);
                return;
            }

            campo.setCustomValidity("");

            if (!campo.value.trim()) {
                campo.setCustomValidity("Preencha este campo.");
            }

            // CEP deve conter exatamente oito números.
            if (nome.startsWith("Cep") &&
                campo.value.trim() &&
                !/^\d{8}$/.test(campo.value.trim())) {

                campo.setCustomValidity(
                    "Informe um CEP com 8 números."
                );
            }

            if (!campo.checkValidity()) {
                campo.reportValidity();
                campo.focus();
                return;
            }
        }

        // Esconde endereços e mostra embalagem.
        etapaEnderecos.hidden = true;
        etapaEmbalagem.hidden = false;

        // Atualiza o indicador de etapas.
        indicadorEnderecos.classList.remove("atual");
        indicadorEnderecos.removeAttribute("aria-current");

        indicadorEmbalagem.classList.add("atual");
        indicadorEmbalagem.setAttribute("aria-current", "step");

        if (subtitulo) {
            subtitulo.textContent = "Dados da sua embalagem";
        }

        window.scrollTo({
            top: 0,
            behavior: "smooth"
        });
    });

    voltar.addEventListener("click", function () {

        etapaEmbalagem.hidden = true;
        etapaEnderecos.hidden = false;

        indicadorEmbalagem.classList.remove("atual");
        indicadorEmbalagem.removeAttribute("aria-current");

        indicadorEnderecos.classList.add("atual");
        indicadorEnderecos.setAttribute("aria-current", "step");

        if (subtitulo) {
            subtitulo.textContent = "Coleta no seu endereço";
        }

        window.scrollTo({
            top: 0,
            behavior: "smooth"
        });
    });

});

/* ============================================
   ETAPA 2 - DADOS DA EMBALAGEM
   Câmera, galeria, tamanho e peso
   ============================================ */

document.addEventListener("DOMContentLoaded", function () {

    const etapa = document.getElementById("etapaEmbalagem");

    if (!etapa) return;

    // =====================================
    // 1. FOTO - CÂMERA E GALERIA
    // =====================================

    const inputGaleria = document.getElementById("fotoEmbalagem");
    const inputCamera = document.getElementById("fotoCameraEmbalagem");

    const botaoGaleria = document.getElementById(
        "selecionarFotoEmbalagem"
    );

    const botaoCamera = document.getElementById(
        "tirarFotoEmbalagem"
    );

    const areaFoto = document.getElementById(
        "areaFotoEmbalagem"
    );

    const previewFoto = document.getElementById(
        "previewFotoEmbalagem"
    );

    const placeholderFoto = document.getElementById(
        "placeholderFotoEmbalagem"
    );

    let urlFotoAnterior = null;

    function mostrarFoto(input, outroInput) {

        const arquivo = input.files?.[0];

        if (!arquivo) return;

        if (!arquivo.type.startsWith("image/")) {
            alert("Selecione um arquivo de imagem.");
            input.value = "";
            return;
        }

        if (arquivo.size > 8 * 1024 * 1024) {
            alert("A imagem deve ter no máximo 8 MB.");
            input.value = "";
            return;
        }

        // Mantém apenas uma foto selecionada.
        outroInput.value = "";

        if (urlFotoAnterior) {
            URL.revokeObjectURL(urlFotoAnterior);
        }

        urlFotoAnterior = URL.createObjectURL(arquivo);

        previewFoto.src = urlFotoAnterior;
        previewFoto.hidden = false;
        placeholderFoto.hidden = true;
    }

    if (
        inputGaleria &&
        inputCamera &&
        botaoGaleria &&
        botaoCamera &&
        areaFoto &&
        previewFoto &&
        placeholderFoto
    ) {

        botaoGaleria.addEventListener("click", function () {
            inputGaleria.click();
        });

        botaoCamera.addEventListener("click", function () {
            inputCamera.click();
        });

        areaFoto.addEventListener("click", function () {
            inputGaleria.click();
        });

        inputGaleria.addEventListener("change", function () {
            mostrarFoto(inputGaleria, inputCamera);
        });

        inputCamera.addEventListener("change", function () {
            mostrarFoto(inputCamera, inputGaleria);
        });

    } else {
        console.warn(
            "Elementos de foto da embalagem não encontrados."
        );
    }

    // =====================================
    // 2. TAMANHO DA EMBALAGEM
    // =====================================

    const opcoesTamanho = etapa.querySelectorAll(
        'input[name="TamanhoAproximado"]'
    );

    const campoDimensoes = document.getElementById(
        "campoDimensoesEmbalagem"
    );

    opcoesTamanho.forEach(function (opcao) {

        opcao.addEventListener("change", function () {

            if (campoDimensoes) {
                campoDimensoes.hidden = false;
            }

        });

    });

    // =====================================
    // 3. PESO DA EMBALAGEM
    // =====================================

    const opcoesPeso = etapa.querySelectorAll(
        'input[name="FaixaPeso"]'
    );

    const campoPeso = document.getElementById(
        "campoPesoExato"
    );

    opcoesPeso.forEach(function (opcao) {

        opcao.addEventListener("change", function () {

            if (campoPeso) {
                campoPeso.hidden = false;
            }

        });

    });

});

/* ============================================
   NAVEGAÇÃO - EMBALAGEM PARA PAGAMENTO
   ============================================ */

document.addEventListener("DOMContentLoaded", function () {

    const etapaEmbalagem =
        document.getElementById("etapaEmbalagem");

    const etapaPagamento =
        document.getElementById("etapaPagamento");

    const botaoProximo =
        document.getElementById("proximoPagamento");

    const botaoVoltar =
        document.getElementById("voltarEmbalagem");

    const indicadorEmbalagem =
        document.getElementById("indicadorEmbalagem");

    const indicadorPagamento =
        document.getElementById("indicadorPagamento");

    const subtitulo =
        document.getElementById("subtituloEnvio");

    const descricao =
        document.getElementById("DescricaoItem");

    if (!etapaEmbalagem ||
        !etapaPagamento ||
        !botaoProximo ||
        !botaoVoltar ||
        !descricao) {
        return;
    }

    const opcoesTamanho = etapaEmbalagem.querySelectorAll(
        'input[name="TamanhoAproximado"]'
    );

    const opcoesPeso = etapaEmbalagem.querySelectorAll(
        'input[name="FaixaPeso"]'
    );

    function obterTamanho() {
        return etapaEmbalagem.querySelector(
            'input[name="TamanhoAproximado"]:checked'
        );
    }

    function obterPeso() {
        return etapaEmbalagem.querySelector(
            'input[name="FaixaPeso"]:checked'
        );
    }

    // Verifica se os dados obrigatórios estão preenchidos.
    function atualizarBotao() {

        const descricaoPreenchida =
            descricao.value.trim().length > 0;

        const tamanhoSelecionado =
            obterTamanho() !== null;

        const pesoSelecionado =
            obterPeso() !== null;

        botaoProximo.disabled = !(
            descricaoPreenchida &&
            tamanhoSelecionado &&
            pesoSelecionado
        );
    }

    descricao.addEventListener("input", atualizarBotao);

    opcoesTamanho.forEach(function (opcao) {
        opcao.addEventListener("change", atualizarBotao);
    });

    opcoesPeso.forEach(function (opcao) {
        opcao.addEventListener("change", atualizarBotao);
    });

    function valorCampo(id) {
        return document.getElementById(id)?.value || "";
    }

    // Abre a terceira etapa.
    botaoProximo.addEventListener("click", function () {

        atualizarBotao();

        if (botaoProximo.disabled) return;

        const tamanho = obterTamanho();
        const peso = obterPeso();

        const nomesTamanho = {
            Pequeno: "Pequeno",
            Medio: "Médio",
            Grande: "Grande",
            ExtraGrande: "Extra Grande"
        };

        const nomesPeso = {
            ate1: "Até 1 kg",
            "1a5": "1–5 kg",
            "5a15": "5–15 kg",
            "15a30": "15–30 kg",
            acima30: "Acima de 30 kg"
        };

        document.getElementById("resumoOrigem").textContent =
            [
                valorCampo("RuaOrigem"),
                valorCampo("NumeroOrigem"),
                valorCampo("CidadeOrigem")
            ].filter(Boolean).join(", ");

        document.getElementById("resumoDestino").textContent =
            [
                valorCampo("RuaDestino"),
                valorCampo("NumeroDestino"),
                valorCampo("CidadeDestino")
            ].filter(Boolean).join(", ");

        document.getElementById("resumoEmbalagem").textContent =
            descricao.value.trim() +
            " — " + nomesTamanho[tamanho.value];

        document.getElementById("resumoPeso").textContent =
            nomesPeso[peso.value];

        etapaEmbalagem.hidden = true;
        etapaPagamento.hidden = false;

        indicadorEmbalagem.classList.remove("atual");
        indicadorEmbalagem.removeAttribute("aria-current");

        indicadorPagamento.classList.add("atual");
        indicadorPagamento.setAttribute("aria-current", "step");

        if (subtitulo) {
            subtitulo.textContent = "Resumo e pagamento";
        }

        window.scrollTo({
            top: 0,
            behavior: "smooth"
        });
    });

    // Volta para a etapa de embalagem.
    botaoVoltar.addEventListener("click", function () {

        etapaPagamento.hidden = true;
        etapaEmbalagem.hidden = false;

        indicadorPagamento.classList.remove("atual");
        indicadorPagamento.removeAttribute("aria-current");

        indicadorEmbalagem.classList.add("atual");
        indicadorEmbalagem.setAttribute("aria-current", "step");

        if (subtitulo) {
            subtitulo.textContent = "Dados da sua embalagem";
        }

        window.scrollTo({
            top: 0,
            behavior: "smooth"
        });
    });

    atualizarBotao();

});

/* ============================================
   ETAPA 3 - COTAÇÃO E CONFIRMAÇÃO
   ============================================ */

document.addEventListener("DOMContentLoaded", function () {
    const formulario = document.getElementById("formEnvio");
    const proximo = document.getElementById("proximoPagamento");
    const voltar = document.getElementById("voltarEmbalagem");
    const confirmar = document.getElementById("confirmarSolicitacao");
    const recalcular = document.getElementById("recalcularCotacao");

    if (!formulario || !confirmar) return;

    const valor = document.getElementById("valorFreteCalculado");
    const distancia = document.getElementById("distanciaEntrega");
    const tempo = document.getElementById("tempoEntrega");
    const mensagem = document.getElementById("mensagemCotacao");
    const retorno = document.getElementById("mensagemConfirmacao");
    const formatoMoeda = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

    let codigoCotacao;
    let consulta;
    let confirmando = false;

    function atualizarBotao() {
        confirmar.disabled = confirmando || !codigoCotacao ||
            !formulario.querySelector('input[name="MetodoPagamento"]:checked');
        voltar.disabled = confirmando;
    }

    function dadosFormulario() {
        const dados = new URLSearchParams();
        for (const [nome, conteudo] of new FormData(formulario)) {
            if (typeof conteudo === "string") dados.append(nome, conteudo);
        }
        return dados;
    }

    async function enviar(url, dados, signal) {
        const resposta = await fetch(url, {
            method: "POST",
            body: dados,
            signal,
            redirect: "error"
        });
        const resultado = resposta.headers.get("content-type")?.includes("application/json")
            ? await resposta.json() : {};
        return { resposta, resultado };
    }

    async function cotar() {
        consulta?.abort();
        const pedido = new AbortController();
        consulta = pedido;
        codigoCotacao = undefined;
        atualizarBotao();
        recalcular.hidden = true;
        retorno.textContent = "";
        valor.textContent = "Calculando...";
        distancia.textContent = "— km";
        tempo.textContent = "— min";
        mensagem.textContent = "Consultando a rota entre os endereços...";

        try {
            const { resposta, resultado } = await enviar(
                formulario.dataset.urlCotacao, dadosFormulario(), pedido.signal);
            if (pedido.signal.aborted) return;

            if (!resposta.ok || !resultado.codigo) {
                throw new Error(resultado.mensagem || "Não foi possível calcular o frete.");
            }

            codigoCotacao = resultado.codigo;
            valor.textContent = formatoMoeda.format(resultado.valor);
            distancia.textContent = Number(resultado.distanciaKm).toLocaleString("pt-BR", {
                maximumFractionDigits: 1
            }) + " km";
            tempo.textContent = resultado.tempoMinutos + " min";
            mensagem.textContent = "Cotação válida por 10 minutos.";
        } catch (erro) {
            if (pedido.signal.aborted) return;
            valor.textContent = "Cotação indisponível";
            mensagem.textContent = erro.message;
            recalcular.hidden = false;
        }
        atualizarBotao();
    }

    proximo.addEventListener("click", cotar);
    recalcular.addEventListener("click", cotar);
    voltar.addEventListener("click", function () {
        consulta?.abort();
        codigoCotacao = undefined;
        atualizarBotao();
    });
    formulario.addEventListener("change", atualizarBotao);
    formulario.addEventListener("submit", event => event.preventDefault());

    confirmar.addEventListener("click", async function () {
        if (confirmar.disabled) return;

        const dados = dadosFormulario();
        dados.set("CodigoCotacao", codigoCotacao);
        confirmando = true;
        atualizarBotao();
        retorno.textContent = "Registrando a solicitação...";
        let registrada = false;

        try {
            const { resposta, resultado } = await enviar(formulario.action, dados);
            if (!resposta.ok || !resultado.destino) {
                if (resposta.status === 409) {
                    codigoCotacao = undefined;
                    valor.textContent = "Cotação indisponível";
                    distancia.textContent = "— km";
                    tempo.textContent = "— min";
                    mensagem.textContent = "Calcule novamente para consultar o frete.";
                    recalcular.hidden = false;
                }
                retorno.textContent = resultado.mensagem || "Não foi possível confirmar. Verifique sua sessão e tente novamente.";
                return;
            }

            retorno.textContent = "Solicitação registrada. Pagamento pendente.";
            window.location.assign(resultado.destino);
            registrada = true;
            return;
        } catch {
            retorno.textContent = "A confirmação não pôde ser verificada. Tente novamente nesta tela.";
        } finally {
            if (!registrada) {
                confirmando = false;
                atualizarBotao();
            }
        }
    });
});

/* ==========================================
   CSU05 - ATUALIZAR STATUS DA ENTREGA
   ========================================== */

document.addEventListener("DOMContentLoaded", function () {

    const acompanhamento = document.querySelector(
        '[data-aco-refresh="true"]'
    );

    if (!acompanhamento) return;

    window.setTimeout(function () {

        window.location.reload();

    }, 30000);

});
