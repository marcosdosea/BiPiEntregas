-- Funcionalidade: Consultar ganhos e pedir repasse
-- Cria a tabela que registra os pedidos de saque do entregador.

CREATE TABLE IF NOT EXISTS `repasse` (
  `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
  `valor` DECIMAL(10,2) NOT NULL,
  `dataSolicitacao` DATETIME NOT NULL,
  `dataPagamento` DATETIME NULL,
  `status` ENUM('S','P','R') NOT NULL DEFAULT 'S' COMMENT 'SOLICITADO = S\nPAGO = P\nRECUSADO = R',
  `idEntregador` INT UNSIGNED NOT NULL,
  `idDadosBancario` INT UNSIGNED NOT NULL,
  PRIMARY KEY (`id`),
  INDEX `fk_Repasse_Pessoa1_idx` (`idEntregador` ASC),
  INDEX `fk_Repasse_DadosBancario1_idx` (`idDadosBancario` ASC),
  CONSTRAINT `fk_Repasse_Pessoa1`
    FOREIGN KEY (`idEntregador`)
    REFERENCES `pessoa` (`id`)
    ON DELETE NO ACTION
    ON UPDATE NO ACTION,
  CONSTRAINT `fk_Repasse_DadosBancario1`
    FOREIGN KEY (`idDadosBancario`)
    REFERENCES `dadosbancario` (`id`)
    ON DELETE NO ACTION
    ON UPDATE NO ACTION
) ENGINE = InnoDB;
